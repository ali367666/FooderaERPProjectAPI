using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.Fiscal.Services;

public class ReturnFiscalService : IReturnFiscalService
{
    private const string OriginalNotSent = "İlkin satış vergi kassasına göndərilməyib, qaytarma da göndərilmədi.";

    private readonly IFiscalReturnRepository _returns;
    private readonly IFiscalGateway _gateway;
    private readonly ILogger<ReturnFiscalService> _logger;

    public ReturnFiscalService(
        IFiscalReturnRepository returns, IFiscalGateway gateway, ILogger<ReturnFiscalService> logger)
    {
        _returns = returns;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<FiscalResult?> RegisterStoreReturnAsync(int returnId, CancellationToken ct)
    {
        try
        {
            var back = await _returns.GetStoreReturnAsync(returnId, ct);
            // A repeated request finds the return already handled.
            if (back is null || !back.StoreSale.IsFiscal || back.FiscalStatus != StoreFiscalStatus.NotRequired)
                return null;

            var payments = new List<FiscalReceiptPayment>();
            if (back.RefundAmount > 0)
                payments.Add(new FiscalReceiptPayment(back.RefundMethod.ToString(), back.RefundAmount));
            if (back.DebtCreditAmount > 0)
                payments.Add(new FiscalReceiptPayment("Debt", back.DebtCreditAmount));
            if (back.BonusRefundAmount > 0)
                payments.Add(new FiscalReceiptPayment("Bonus", back.BonusRefundAmount));

            var receipt = new FiscalReceipt(
                back.DocumentNo,
                back.TotalAmount,
                back.Lines
                    .Select(l => new FiscalReceiptLine(
                        l.ProductName, l.Quantity, l.UnitAmount, l.Amount, l.StoreSaleLine.VatPercent))
                    .ToList(),
                payments);

            var result = back.StoreSale.FiscalStatus == StoreFiscalStatus.Confirmed
                ? await _gateway.RegisterReturnAsync(
                    back.CompanyId, back.RestaurantId, receipt, back.StoreSale.FiscalReceiptNo, ct)
                : FiscalResult.NotSupported(OriginalNotSent);

            back.FiscalStatus = result.Status;
            back.FiscalReceiptNo = result.ReceiptNo;
            back.FiscalError = Shorten(result.Error);
            await _returns.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            // The goods and the money are already back: a fiscal problem must not undo the return.
            _logger.LogWarning(ex, "Fiscal registration failed for store return {ReturnId}", returnId);
            return null;
        }
    }

    public async Task<FiscalResult?> RegisterSaleReturnAsync(int saleReturnId, CancellationToken ct)
    {
        try
        {
            var back = await _returns.GetSaleReturnAsync(saleReturnId, ct);
            if (back is null || !back.Order.IsFiscal || back.FiscalStatus != StoreFiscalStatus.NotRequired)
                return null;

            var receipt = new FiscalReceipt(
                back.ReturnNumber,
                back.TotalAmount,
                back.Lines
                    .Select(l => new FiscalReceiptLine(
                        l.MenuItem.Name, l.Quantity,
                        l.Quantity == 0 ? 0 : Math.Round(l.Amount / l.Quantity, 2), l.Amount, l.MenuItem.VatPercent))
                    .ToList(),
                new[] { new FiscalReceiptPayment(back.PaymentMethod.ToString(), back.TotalAmount) });

            var result = back.Order.FiscalStatus == StoreFiscalStatus.Confirmed
                ? await _gateway.RegisterReturnAsync(
                    back.CompanyId, back.RestaurantId, receipt, back.Order.FiscalReceiptNo, ct)
                : FiscalResult.NotSupported(OriginalNotSent);

            back.FiscalStatus = result.Status;
            back.FiscalReceiptNo = result.ReceiptNo;
            back.FiscalError = Shorten(result.Error);
            await _returns.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fiscal registration failed for sale return {ReturnId}", saleReturnId);
            return null;
        }
    }

    private static string? Shorten(string? error) => error is { Length: > 500 } ? error[..500] : error;
}
