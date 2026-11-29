using Application.StoreMode.Fiscal.Models;
using Domain.Entities.StoreMode;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>
/// The seam to a fiscal device. No device model or protocol is fixed yet (see the decision log), so the shipped
/// implementation says "not configured"; a real adapter is added by implementing this and registering it instead.
/// </summary>
public interface IStoreFiscalDevice
{
    Task<StoreFiscalResult> RegisterSaleAsync(StoreSale sale, CancellationToken ct);
}
