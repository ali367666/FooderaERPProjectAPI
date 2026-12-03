using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;

namespace Application.StoreMode.Corrections;

/// <summary>The two doors in front of every correction: the SuperAdmin opened it for the company, and a reason was written.</summary>
internal static class StoreCorrectionGuard
{
    public static async Task<string> EnsureAsync(
        ICompanySettingsRepository settings, int companyId, string? reason, CancellationToken ct)
    {
        if ((await settings.GetByCompanyIdAsync(companyId, ct))?.StoreCorrectionsAllowed != true)
            throw new BadRequestException("Bu şirkət üçün düzəlişlərə SuperAdmin icazə verməyib.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("Düzəlişin səbəbini yazın.");
        return reason.Trim();
    }
}
