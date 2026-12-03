using Application.StoreMode.Fiscal.Models;
using Domain.Entities.StoreMode;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>
/// The store's seam to a fiscal device. The shipped implementation passes the sale to <see cref="IFiscalGateway"/>,
/// which picks the adapter of the branch's device; brands are added as <see cref="IFiscalAdapter"/> classes.
/// </summary>
public interface IStoreFiscalDevice
{
    Task<StoreFiscalResult> RegisterSaleAsync(StoreSale sale, CancellationToken ct);
}
