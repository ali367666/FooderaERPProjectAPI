namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Tells the platform SuperAdmin about wrong keys, and about computers locked for wrong codes or keys.</summary>
public interface ISecurityAlert
{
    /// <summary>Never fails the caller: a notice that cannot be delivered is only logged.</summary>
    Task ReportAsync(string what, string? ipAddress, CancellationToken cancellationToken);
}
