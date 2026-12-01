using Application.Fiscal.Models;
using Domain.Enums;

namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>
/// Talks to the fiscal registers of one brand. A new brand is added by implementing this in
/// Infrastructure/Services/Fiscal and registering it in the infrastructure registration; nothing else changes.
/// </summary>
public interface IFiscalAdapter
{
    FiscalDeviceProvider Provider { get; }

    Task<FiscalResult> RegisterSaleAsync(FiscalDeviceConnection device, FiscalReceipt receipt, CancellationToken ct);

    Task<FiscalResult> RegisterReturnAsync(
        FiscalDeviceConnection device, FiscalReceipt receipt, string? originalReceiptNo, CancellationToken ct);

    Task<FiscalResult> CheckConnectionAsync(FiscalDeviceConnection device, CancellationToken ct);
}
