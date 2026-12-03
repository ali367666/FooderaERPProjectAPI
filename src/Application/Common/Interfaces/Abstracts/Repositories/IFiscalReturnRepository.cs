namespace Application.Common.Interfaces.Abstracts.Repositories;

/// <summary>The returns as the fiscal register needs them: with their lines and the sale they give back.</summary>
public interface IFiscalReturnRepository
{
    Task<Domain.Entities.StoreMode.StoreSaleReturn?> GetStoreReturnAsync(int id, CancellationToken ct);

    Task<Domain.Entities.SaleReturn?> GetSaleReturnAsync(int id, CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);
}
