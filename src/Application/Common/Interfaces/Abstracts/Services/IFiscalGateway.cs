using Application.Fiscal.Models;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Sends a fiscal operation to a branch's device through the adapter of its brand. Never throws.</summary>
public interface IFiscalGateway
{
    Task<FiscalResult> RegisterSaleAsync(int companyId, int restaurantId, FiscalReceipt receipt, CancellationToken ct);

    Task<FiscalResult> RegisterReturnAsync(
        int companyId, int restaurantId, FiscalReceipt receipt, string? originalReceiptNo, CancellationToken ct);

    Task<FiscalResult> CheckConnectionAsync(Domain.Entities.FiscalDevice device, CancellationToken ct);
}
