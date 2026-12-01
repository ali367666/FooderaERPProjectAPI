using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Application.StoreMode.Fiscal.Models;
using Domain.Entities.StoreMode;
using Domain.Enums;

namespace Application.StoreMode.Fiscal;

/// <summary>A store sale goes to the same gateway as a restaurant payment.</summary>
public sealed class GatewayStoreFiscalDevice : IStoreFiscalDevice
{
    private readonly IFiscalGateway _gateway;

    public GatewayStoreFiscalDevice(IFiscalGateway gateway)
    {
        _gateway = gateway;
    }

    public async Task<StoreFiscalResult> RegisterSaleAsync(StoreSale sale, CancellationToken ct)
    {
        var receipt = new FiscalReceipt(
            sale.DocumentNo,
            sale.Total,
            sale.Lines
                .Select(l => new FiscalReceiptLine(l.ProductName, l.Quantity, l.UnitPrice, l.LineTotal, l.VatPercent))
                .ToList(),
            sale.Payments.Select(p => new FiscalReceiptPayment(p.Method.ToString(), p.Amount)).ToList());

        var result = await _gateway.RegisterSaleAsync(sale.CompanyId, sale.RestaurantId, receipt, ct);

        return new StoreFiscalResult(
            result.IsConfirmed, result.ReceiptNo, result.Error,
            Unsupported: result.Status == StoreFiscalStatus.NotSupported);
    }
}
