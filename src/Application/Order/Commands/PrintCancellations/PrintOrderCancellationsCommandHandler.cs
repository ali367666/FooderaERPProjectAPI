using System.Text;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Orders.Commands.PrintCancellations;

/// <summary>
/// "Ləğv çeki": when products the kitchen already has are cancelled, the station that got them is told to stop (or to
/// ignore them), and the cashier gets the same slip. Each cancellation is printed once; one that a station did not get
/// stays waiting, whatever the cashier's printer did, and goes out on the next call.
/// </summary>
public class PrintOrderCancellationsCommandHandler : IRequestHandler<PrintOrderCancellationsCommand, CancellationSlipResult>
{
    private readonly IOrderCancellationRepository _cancellationRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IPrinterRepository _printerRepository;
    private readonly ICompanySettingsRepository _companySettingsRepository;
    private readonly INetworkPrinterService _networkPrinterService;
    private readonly ICurrentUserService _currentUserService;

    public PrintOrderCancellationsCommandHandler(
        IOrderCancellationRepository cancellationRepository,
        IOrderRepository orderRepository,
        IMenuItemRepository menuItemRepository,
        IPrinterRepository printerRepository,
        INetworkPrinterService networkPrinterService,
        ICurrentUserService currentUserService,
        ICompanySettingsRepository companySettingsRepository)
    {
        _companySettingsRepository = companySettingsRepository;
        _cancellationRepository = cancellationRepository;
        _orderRepository = orderRepository;
        _menuItemRepository = menuItemRepository;
        _printerRepository = printerRepository;
        _networkPrinterService = networkPrinterService;
        _currentUserService = currentUserService;
    }

    public async Task<CancellationSlipResult> Handle(PrintOrderCancellationsCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        var order = await _orderRepository.GetByIdAsync(request.OrderId, companyId, cancellationToken)
            ?? throw new NotFoundException("Sifariş tapılmadı.");

        var pending = await _cancellationRepository.GetUnprintedAfterKitchenAsync(order.Id, companyId, cancellationToken);
        if (pending.Count == 0)
            return new CancellationSlipResult(0, new List<string>());

        // Where each cancelled product goes: the printer its dish is sent to, and the branch's cashier printer.
        var settings = await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);
        var widthDots = ReceiptPaper.WidthDots(settings?.ReceiptPaperWidth);
        var cashier = await _printerRepository.GetPrimaryAsync(companyId, order.RestaurantId, null, cancellationToken);
        if (cashier is not null && !cashier.IsActive)
            cashier = null;

        // A whole cancelled order is one record: its slip names every product the kitchen was given.
        var source = new Dictionary<Domain.Entities.OrderCancellation, Domain.Entities.OrderCancellation>();
        foreach (var record in pending)
        {
            if (!record.IsWholeOrder)
            {
                source[record] = record;
                continue;
            }

            var all = order.Lines.DistinctBy(x => x.Id).ToList();
            foreach (var line in all.Where(x => x.KitchenPrintedAt != null).OrderBy(x => x.Id))
            {
                var set = line.ParentLineId is int parentId ? all.FirstOrDefault(x => x.Id == parentId) : null;
                var product = set is null
                    ? OrderCancellations.ForLine(order, line, record.Reason, record.Note, beforeKitchen: false, userId: null)
                    : OrderCancellations.ForSetPart(order, set, line, record.Reason, record.Note, userId: null);
                product.CancelledByName = record.CancelledByName;
                source[product] = record;
            }
        }

        var targets = new Dictionary<int, (Domain.Entities.Printer Printer, List<Domain.Entities.OrderCancellation> Items)>();
        var routes = new Dictionary<Domain.Entities.OrderCancellation, List<int>>();
        // The printer that must get the slip: the station's, or the cashier's for a product without one.
        var required = new Dictionary<Domain.Entities.OrderCancellation, int>();
        foreach (var item in source.Keys)
        {
            routes[item] = new List<int>();

            if (item.MenuItemId is int menuItemId)
            {
                var menuItem = await _menuItemRepository.GetByIdAsync(menuItemId, companyId, cancellationToken);
                var kitchenPrinterId = menuItem is null
                    ? null
                    : menuItem.IsSet ? menuItem.SetPrinterId ?? menuItem.PrinterId : menuItem.PrinterId;
                if (kitchenPrinterId is int printerId)
                {
                    var printer = await _printerRepository.GetByIdAsync(printerId, companyId, cancellationToken);
                    if (printer is { IsActive: true })
                    {
                        AddTarget(targets, routes, printer, item);
                        required[item] = printer.Id;
                    }
                }
            }

            if (cashier is not null)
            {
                AddTarget(targets, routes, cashier, item);
                required.TryAdd(item, cashier.Id);
            }
        }

        var now = DateTime.UtcNow;
        var failedPrinters = new HashSet<int>();

        foreach (var (printer, items) in targets.Values)
        {
            try
            {
                await _networkPrinterService.PrintAsync(
                    printer.PrintAddress, printer.Port, BuildSlip(order, items, now), cancellationToken, printer.Language, widthDots);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One printer being off must not stop the other one from getting its slip.
                failedPrinters.Add(printer.Id);
                Serilog.Log.Warning(ex, "Ləğv çeki printerə çatmadı: printer {PrinterId} ({PrinterName}), sifariş {OrderId}",
                    printer.Id, printer.Name, order.Id);
            }
        }

        // Printed once every station of the record has it. Nothing to print (no printer set anywhere) is not worth asking again.
        var missed = required.Where(x => failedPrinters.Contains(x.Value)).ToList();
        var waiting = missed.Select(x => source[x.Key]).ToHashSet();
        foreach (var record in pending.Where(x => !waiting.Contains(x)))
            record.PrintedAtUtc = now;
        await _cancellationRepository.SaveChangesAsync(cancellationToken);

        // A slip that did not reach its printer never stops the till, but the cashier is told which one, so that somebody
        // tells the kitchen.
        return new CancellationSlipResult(source.Count,
            missed.Select(x => targets[x.Value].Printer.Name).Distinct().ToList());
    }

    private static void AddTarget(
        Dictionary<int, (Domain.Entities.Printer Printer, List<Domain.Entities.OrderCancellation> Items)> targets,
        Dictionary<Domain.Entities.OrderCancellation, List<int>> routes, Domain.Entities.Printer printer,
        Domain.Entities.OrderCancellation item)
    {
        // The same printer named twice (the dish's printer is the cashier's) gets one slip.
        if (routes[item].Contains(printer.Id))
            return;
        routes[item].Add(printer.Id);

        if (!targets.TryGetValue(printer.Id, out var entry))
            targets[printer.Id] = entry = (printer, new List<Domain.Entities.OrderCancellation>());
        entry.Items.Add(item);
    }

    private static string BuildSlip(Domain.Entities.Order order, List<Domain.Entities.OrderCancellation> items, DateTime now)
    {
        var sb = new StringBuilder();
        sb.AppendLine(order.Restaurant?.Name ?? "");
        sb.AppendLine("*** LƏĞV ***");
        sb.AppendLine(new string('-', 32));
        sb.AppendLine($"Masa: {order.Table?.Name ?? "-"}");
        sb.AppendLine($"Sifariş: {order.OrderNumber}");
        sb.AppendLine($"Vaxt: {BusinessTime.FromUtc(now):dd.MM.yyyy HH:mm}");
        sb.AppendLine($"Ləğv edən: {items[0].CancelledByName}");
        sb.AppendLine(new string('-', 32));

        foreach (var item in items)
        {
            sb.AppendLine($"LƏĞV: {item.Quantity} x {item.MenuItemName}");
            sb.AppendLine($"   Səbəb: {item.Reason}");
            if (!string.IsNullOrWhiteSpace(item.Note))
                sb.AppendLine($"   Qeyd: {item.Note}");
        }

        sb.AppendLine(new string('-', 32));
        return sb.ToString();
    }
}
