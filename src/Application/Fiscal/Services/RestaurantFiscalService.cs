using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.Fiscal.Services;

/// <summary>
/// Builds the fiscal receipt of a restaurant payment. Payments taken together (a bill split over cash and card)
/// go as one receipt; a bill paid in one go has no payment rows and goes as the whole order.
/// </summary>
public class RestaurantFiscalService : IRestaurantFiscalService
{
    private readonly IOrderRepository _orders;
    private readonly IOrderPaymentRepository _payments;
    private readonly IFiscalGateway _gateway;
    private readonly ILogger<RestaurantFiscalService> _logger;

    public RestaurantFiscalService(
        IOrderRepository orders,
        IOrderPaymentRepository payments,
        IFiscalGateway gateway,
        ILogger<RestaurantFiscalService> logger)
    {
        _orders = orders;
        _payments = payments;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<FiscalResult?> RegisterOrderAsync(int orderId, CancellationToken ct, bool retry = false)
    {
        try
        {
            var order = await _orders.GetByIdWithLinesAsync(orderId, ct);
            if (order is null)
                return null;

            var all = await _payments.GetByOrderIdAsync(orderId, ct);
            var pending = all.Where(p => p.IsFiscal && Waits(p.FiscalStatus, p.FiscalError, retry)).ToList();

            FiscalResult? result = null;

            // Payments taken together are one receipt; each earlier visit to the till stays its own.
            foreach (var group in pending.GroupBy(p => p.PaidAtUtc).OrderBy(g => g.Key))
            {
                var payments = group.ToList();
                result = await _gateway.RegisterSaleAsync(
                    order.CompanyId, order.RestaurantId, FromPayments(order, payments), ct);

                foreach (var payment in payments)
                {
                    payment.FiscalStatus = result.Status;
                    payment.FiscalReceiptNo = result.ReceiptNo;
                    payment.FiscalError = Shorten(result.Error);
                }
            }

            if (all.Count == 0 && order.IsPaid && order.IsFiscal && Waits(order.FiscalStatus, order.FiscalError, retry))
                result = await _gateway.RegisterSaleAsync(order.CompanyId, order.RestaurantId, FromOrder(order), ct);

            if (result is null)
                return null;

            order.FiscalStatus = result.Status;
            order.FiscalReceiptNo = result.ReceiptNo;
            order.FiscalError = Shorten(result.Error);
            await _orders.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            // The money is already taken: a fiscal problem must not undo the payment.
            _logger.LogWarning(ex, "Fiscal registration failed for order {OrderId}", orderId);
            return null;
        }
    }

    /// <summary>
    /// Not sent yet, or — on a retry — tried without success. Records without a reason are from before sales were
    /// sent at all and are never sent late.
    /// </summary>
    private static bool Waits(StoreFiscalStatus status, string? error, bool retry) =>
        status == StoreFiscalStatus.NotRequired
        || (retry && status is StoreFiscalStatus.Failed or StoreFiscalStatus.NotSupported && error is not null);

    private static string? Shorten(string? error) => error is { Length: > 500 } ? error[..500] : error;

    private static FiscalReceipt FromPayments(Domain.Entities.Order order, List<Domain.Entities.OrderPayment> payments)
    {
        var total = payments.Sum(p => p.Amount + (p.ServiceChargeAmount ?? 0));
        var lines = JoinAlike(payments
            .SelectMany(p => p.Lines)
            .Select(l => new FiscalReceiptLine(
                l.OrderLine.MenuItem.Name, l.Quantity, l.OrderLine.UnitPrice, l.Amount, l.OrderLine.MenuItem.VatPercent)));
        AddRest(lines, total);

        return new FiscalReceipt(
            $"{order.OrderNumber}-P{payments[0].Id}",
            total,
            lines,
            payments.Select(p => new FiscalReceiptPayment(p.Method.ToString(), p.Amount + (p.ServiceChargeAmount ?? 0))).ToList());
    }

    private static FiscalReceipt FromOrder(Domain.Entities.Order order)
    {
        var lines = JoinAlike(order.Lines
            .Where(l => l.Status != OrderLineStatus.Cancelled && l.LineTotal > 0)
            .Select(l => new FiscalReceiptLine(
                l.MenuItem.Name, l.Quantity, l.UnitPrice, l.LineTotal, l.MenuItem.VatPercent)));
        AddRest(lines, order.TotalAmount);

        return new FiscalReceipt(
            order.ReceiptNumber ?? order.OrderNumber,
            order.TotalAmount,
            lines,
            new[] { new FiscalReceiptPayment(order.PaymentMethod?.ToString() ?? "Cash", order.TotalAmount) });
    }

    /// <summary>The same product at the same price is one row with the total, as on the printed bill.</summary>
    private static List<FiscalReceiptLine> JoinAlike(IEnumerable<FiscalReceiptLine> lines) => lines
        .GroupBy(l => (l.Name, l.UnitPrice, l.VatPercent))
        .Select(g => g.First() with { Quantity = g.Sum(l => l.Quantity), Total = g.Sum(l => l.Total) })
        .ToList();

    /// <summary>Discounts, service charge and table rental make the lines differ from what was paid.</summary>
    private static void AddRest(List<FiscalReceiptLine> lines, decimal total)
    {
        var rest = total - lines.Sum(l => l.Total);
        if (rest != 0)
            lines.Add(new FiscalReceiptLine(rest > 0 ? "Əlavə haqq" : "Endirim", 1, rest, rest, null));
    }
}
