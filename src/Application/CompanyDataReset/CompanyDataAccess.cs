using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;

namespace Application.CompanyDataReset;

internal static class CompanyDataAccess
{
    /// <summary>The company's name; a company admin reaches only their own company, the SuperAdmin any.</summary>
    public static async Task<string> RequireCompanyAsync(
        ICompanyDataResetRepository repository, ICurrentUserService currentUser, int companyId, CancellationToken ct)
    {
        if (!currentUser.IsSuperAdmin && companyId != currentUser.CompanyId)
            throw new BadRequestException("Yalnız öz şirkətinizin datasını sıfırlaya bilərsiniz.");

        return await repository.GetCompanyNameAsync(companyId, ct)
            ?? throw new NotFoundException("Şirkət tapılmadı.");
    }
}
