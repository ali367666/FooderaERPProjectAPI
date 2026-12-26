using System.Text;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Services;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Commands.PrintKitchenTicket;

public class PrintKitchenTicketCommandHandler : IRequestHandler<PrintKitchenTicketCommand, int>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IPrinterRepository _printerRepository;
    private readonly INetworkPrinterService _networkPrinterService;
    private readonly ICompanySettingsRepository _companySettingsRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUserRepository _userRepository;
    private readonly IOrderLineRepository _orderLineRepository;
    private readonly IOrderPaymentRepository _paymentRepository;

    public PrintKitchenTicketCommandHandler(
        IOrderRepository orderRepository,
        IPrinterRepository printerRepository,
        INetworkPrinterService networkPrinterService,
        ICompanySettingsRepository companySettingsRepository,
        ICurrentUserService currentUserService,
        IUserRepository userRepository,
        IOrderLineRepository orderLineRepository,
        IOrderPaymentRepository paymentRepository)
    {
        _orderLineRepository = orderLineRepository;
        _paymentRepository = paymentRepository;
        _orderRepository = orderRepository;
        _printerRepository = printerRepository;
        _networkPrinterService = networkPrinterService;
        _companySettingsRepository = companySettingsRepository;
        _currentUserService = currentUserService;
        _userRepository = userRepository;
    }

    public async Task<int> Handle(PrintKitchenTicketCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        var order = await _orderRepository.GetByIdAsync(request.OrderId, companyId, cancellationToken);
        if (order is null)
            throw new NotFoundException("Sifariş tapılmadı.");

        var settings = await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);
        var isOnHold = order.HoldUntilUtc is not null;

        if (isOnHold && settings?.PrintKitchenOnHold != true)
            throw new BadRequestException("Sifariş gözlədədir — mətbəxə göndərmək üçün əvvəlcə gözləməni ləğv edin.");

        // "Ofisiant təsdiqlə" — on a shared terminal the order's own waiter confirms with their code.
        // Kitchen tickets sent automatically after payment are not asked again.
        if (settings?.WaiterConfirmWithPin == true && order.Status != OrderStatus.Paid)
            await EnsureWaiterPinAsync(order, request.Pin, companyId, cancellationToken);

        var printer = await _printerRepository.GetByIdAsync(request.PrinterId, companyId, cancellationToken);
        if (printer is null)
            throw new NotFoundException("Printer tapılmadı.");
        if (!printer.IsActive)
            throw new BadRequestException("Bu printer deaktivdir.");

        var linesToPrint = order.Lines
            .DistinctBy(x => x.Id)
            .Where(x =>
                x.Status != OrderLineStatus.Cancelled
                && x.KitchenPrintedAt == null
                && (x.MenuItem.IsSet ? x.MenuItem.SetPrinterId ?? x.MenuItem.PrinterId : x.MenuItem.PrinterId) == request.PrinterId)
            .OrderBy(x => x.Id)
            .ToList();

        if (linesToPrint.Count == 0)
            return 0;

        var groupQuantities = settings?.PrintKitchenGroupQuantities ?? false;

        var now = DateTime.UtcNow;

        // Every line goes to the kitchen exactly once: it is claimed here, before printing, so pressing OK again (or from another
        // terminal) at the same time sends nothing twice. Only what this call claimed is printed - a second OK after the first
        // finds nothing new, and a kebab added after the colas were sent goes out alone.
        var claimedIds = await _orderRepository.ClaimKitchenLinesAsync(linesToPrint.Select(x => x.Id).ToList(), now, cancellationToken);
        linesToPrint = linesToPrint.Where(x => claimedIds.Contains(x.Id)).ToList();
        if (linesToPrint.Count == 0)
            return 0;

        // "Mətbəx sifariş qəbzində məhsulları ayrı qəbzlərdə çıxsın" — one ticket per item; a SET
        // stays on one ticket together with its component lines.
        var tickets = settings?.PrintKitchenSeparateTickets == true
            ? linesToPrint.GroupBy(x => x.ParentLineId ?? x.Id).Select(g => g.ToList()).ToList()
            : new List<List<Domain.Entities.OrderLine>> { linesToPrint };

        try
        {
            foreach (var ticketLines in tickets)
            {
                var content = BuildTicketContent(order, ticketLines, now, settings, groupQuantities, isOnHold, chiefCopyOf: null);
                await _networkPrinterService.PrintAsync(printer.PrintAddress, printer.Port, content, cancellationToken, printer.Language,
                        ReceiptPaper.WidthDots(settings?.ReceiptPaperWidth));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A printer that is off or out of paper must not stop the restaurant: the order is already in the system (the kitchen
            // screen shows it) and the till goes on. The ticket is not lost silently — the failure is in the log.
            Serilog.Log.Warning(ex, "Mətbəx çeki printerə çatmadı: printer {PrinterId} ({PrinterName}), sifariş {OrderId}",
                printer.Id, printer.Name, order.Id);
        }

        // ChiefPrint — the head chef gets a copy of every station's ticket on the branch's chief printer.
        if (settings?.PrintChiefCopy == true)
        {
            var chief = await _printerRepository.GetChiefAsync(companyId, order.RestaurantId, null, cancellationToken);
            if (chief is not null && chief.IsActive && chief.Id != printer.Id)
            {
                var chiefContent = BuildTicketContent(order, linesToPrint, now, settings, groupQuantities, isOnHold, chiefCopyOf: printer.Name);
                try
                {
                    await _networkPrinterService.PrintAsync(chief.PrintAddress, chief.Port, chiefContent, cancellationToken, chief.Language,
                        ReceiptPaper.WidthDots(settings?.ReceiptPaperWidth));
                }
                catch
                {
                    // the station ticket already printed — a failed chief copy must not block the kitchen
                }
            }
        }

        foreach (var line in linesToPrint)
            line.KitchenPrintedAt = now; // already stored by the claim; keeps the tracked copy in step

        // Now the kitchen has them, repeats join the line they repeat.
        var paidLineIds = (await _paymentRepository.GetByOrderIdAsync(order.Id, cancellationToken))
            .SelectMany(x => x.Lines)
            .Select(x => x.OrderLineId)
            .ToHashSet();
        var merged = SentLineMerger.Merge(order, paidLineIds);

        _orderRepository.Update(order);
        foreach (var line in merged)
            _orderLineRepository.Delete(line);
        await _orderRepository.SaveChangesAsync(cancellationToken);

        return linesToPrint.Count;
    }

    private async Task EnsureWaiterPinAsync(
        Domain.Entities.Order order, string? pin, int companyId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pin))
            throw new BadRequestException("Ofisiant kodunu daxil edin.");

        var user = await _userRepository.GetByCompanyAndCodeAsync(companyId, pin.Trim(), cancellationToken);
        if (user is null || !user.IsActive || order.Waiter?.UserId != user.Id)
            throw new BadRequestException("Kod bu sifarişin ofisiantına aid deyil.");
    }

    // The settings page shows the same layout (components/kitchen-ticket-preview.tsx): change the two together.
    private static string BuildTicketContent(
        Domain.Entities.Order order,
        List<Domain.Entities.OrderLine> lines,
        DateTime now,
        Domain.Entities.CompanySettings? settings,
        bool groupQuantities,
        bool isOnHold,
        string? chiefCopyOf)
    {
        var sb = new StringBuilder();
        if (settings?.PrintKitchenShowBusinessName ?? true)
            sb.AppendLine(order.Restaurant?.Name ?? "");
        if (!string.IsNullOrWhiteSpace(settings?.KitchenHeaderText))
            sb.AppendLine(settings.KitchenHeaderText);
        sb.AppendLine(chiefCopyOf is null ? "MƏTBƏX" : $"ŞEF NÜSXƏSİ ({chiefCopyOf})");
        if (isOnHold)
            sb.AppendLine("*** GÖZLƏMƏDƏ — HAZIRLAMAYIN ***");
        sb.AppendLine(new string('-', 32));
        sb.AppendLine($"Masa: {order.Table?.Name ?? "-"}");
        if ((settings?.KitchenShowGuestCount ?? true) && order.GuestCount is > 0)
            sb.AppendLine($"Adam sayı: {order.GuestCount}");
        if (settings?.KitchenShowOrderNumber ?? true)
            sb.AppendLine($"Sifariş: {order.OrderNumber}");
        if (settings?.KitchenShowTime ?? true)
            sb.AppendLine($"Vaxt: {BusinessTime.FromUtc(now):dd.MM.yyyy HH:mm}");
        if (order.Waiter is not null && (settings?.KitchenShowWaiterName ?? true))
            sb.AppendLine($"Ofisiant: {order.Waiter.FirstName} {order.Waiter.LastName}");
        sb.AppendLine(new string('-', 32));

        var all = order.Lines.DistinctBy(x => x.Id).ToList();
        var setIds = all.Where(x => x.ParentLineId is not null).Select(x => x.ParentLineId!.Value).ToHashSet();

        AppendLines(sb, BuildPrintLines(lines.Where(x => x.ParentLineId is null && !setIds.Contains(x.Id)).ToList(), now, groupQuantities));

        // A set: its name first (also on a station that only makes a part of it), then what this station makes for it.
        foreach (var set in lines.Where(x => x.ParentLineId is not null || setIds.Contains(x.Id))
                     .GroupBy(x => x.ParentLineId ?? x.Id).OrderBy(g => g.Key))
        {
            var parent = all.FirstOrDefault(x => x.Id == set.Key);
            if (parent is not null)
                AppendLines(sb, BuildPrintLines([parent], now, groupQuantities: false), "SET: ");
            AppendLines(sb, BuildPrintLines(set.Where(x => x.Id != set.Key).ToList(), now, groupQuantities: false));
        }

        sb.AppendLine(new string('-', 32));
        if (!string.IsNullOrWhiteSpace(settings?.KitchenFooterText))
            sb.AppendLine(settings.KitchenFooterText);
        return sb.ToString();
    }

    private static void AppendLines(StringBuilder sb, List<PrintLine> lines, string title = "")
    {
        foreach (var line in lines)
        {
            sb.AppendLine($"{title}{line.Prefix}{line.Quantity} x {line.Name}");
            if (!string.IsNullOrWhiteSpace(line.Note))
                sb.AppendLine($"   Qeyd: {line.Note}");
            if (line.HoldRemainingMinutes is { } minutes)
                sb.AppendLine($"   GÖZLƏDƏ: {minutes} dəq sonra");
        }
    }

    private record PrintLine(string Prefix, int Quantity, string Name, string? Note, double? HoldRemainingMinutes);

    /// <summary>
    /// SET sub-lines and lines with an active hold timer always print individually (grouping
    /// them would hide which parent/hold they belong to). Everything else can be merged by
    /// (menu item, note) when the kitchen-grouping setting is on.
    /// </summary>
    private static List<PrintLine> BuildPrintLines(
        List<Domain.Entities.OrderLine> lines, DateTime now, bool groupQuantities)
    {
        static double? HoldMinutes(Domain.Entities.OrderLine l, DateTime now) =>
            l.HoldUntilUtc is { } holdUntil && holdUntil > now
                ? Math.Ceiling((holdUntil - now).TotalMinutes)
                : null;

        if (!groupQuantities)
        {
            return lines.Select(l => new PrintLine(
                l.ParentLineId is not null ? "  > " : "",
                l.Quantity,
                l.MenuItem is not null ? l.DisplayName : "?",
                l.Note,
                HoldMinutes(l, now))).ToList();
        }

        var groupable = lines.Where(l => l.ParentLineId is null && HoldMinutes(l, now) is null).ToList();
        var ungroupable = lines.Where(l => l.ParentLineId is not null || HoldMinutes(l, now) is not null).ToList();

        var grouped = groupable
            .GroupBy(l => new { Name = l.MenuItem is not null ? l.DisplayName : "?", l.Note })
            .Select(g => new PrintLine("", g.Sum(x => x.Quantity), g.Key.Name, g.Key.Note, null));

        var individual = ungroupable.Select(l => new PrintLine(
            l.ParentLineId is not null ? "  > " : "",
            l.Quantity,
            l.MenuItem is not null ? l.DisplayName : "?",
            l.Note,
            HoldMinutes(l, now)));

        return grouped.Concat(individual).ToList();
    }
}
