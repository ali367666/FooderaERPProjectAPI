using Application.Fiscal.Models;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Gives a saved return back on the fiscal register when the original sale was fiscal. Never throws.</summary>
public interface IReturnFiscalService
{
    Task<FiscalResult?> RegisterStoreReturnAsync(int returnId, CancellationToken ct);

    Task<FiscalResult?> RegisterSaleReturnAsync(int saleReturnId, CancellationToken ct);
}
