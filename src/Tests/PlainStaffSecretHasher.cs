using Application.Common.Interfaces;

namespace Tests;

/// <summary>Keeps values as typed, for tests that are not about how they are stored.</summary>
public class PlainStaffSecretHasher : IStaffSecretHasher
{
    public Task<string> HashAsync(int companyId, string value, CancellationToken cancellationToken) => Task.FromResult(value.Trim());

    public Task<string> ExportCompanyKeyAsync(int companyId, CancellationToken cancellationToken) => Task.FromResult("");

    public Task<string> ProtectAsync(int companyId, string value, CancellationToken cancellationToken) => Task.FromResult(value.Trim());

    public Task<string?> RevealAsync(int companyId, string stored, CancellationToken cancellationToken) => Task.FromResult<string?>(stored);
}
