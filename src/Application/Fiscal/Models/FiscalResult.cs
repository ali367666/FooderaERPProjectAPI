using Domain.Enums;

namespace Application.Fiscal.Models;

/// <summary>
/// The answer to a fiscal operation: Confirmed with the register's receipt number, Failed with the reason, or
/// NotSupported when no adapter can talk to the branch's device.
/// </summary>
public sealed record FiscalResult(StoreFiscalStatus Status, string? ReceiptNo, string? Error)
{
    public bool IsConfirmed => Status == StoreFiscalStatus.Confirmed;

    public static FiscalResult Confirmed(string? receiptNo) => new(StoreFiscalStatus.Confirmed, receiptNo, null);

    public static FiscalResult Failed(string error) => new(StoreFiscalStatus.Failed, null, error);

    public static FiscalResult NotSupported(string reason) => new(StoreFiscalStatus.NotSupported, null, reason);
}
