using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using MediatR;

namespace Application.Company.Commands.SetArchived;

public class SetCompanyArchivedCommandHandler : IRequestHandler<SetCompanyArchivedCommand, BaseResponse>
{
    private readonly ICompanyRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IDeviceAccessService _access;

    public SetCompanyArchivedCommandHandler(ICompanyRepository repository, ICurrentUserService currentUser, IDeviceAccessService access)
    {
        _repository = repository;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<BaseResponse> Handle(SetCompanyArchivedCommand request, CancellationToken ct)
    {
        if (!_currentUser.IsSuperAdmin)
            return BaseResponse.Fail("Bu əməliyyat yalnız SuperAdmin üçündür.");

        var company = await _repository.GetByIdAsync(request.CompanyId, ct);
        if (company is null)
            return BaseResponse.Fail("Şirkət tapılmadı.");
        if (company.CompanyCode == Domain.Constants.PlatformCompany.Code)
            return BaseResponse.Fail(Domain.Constants.PlatformCompany.Message);

        company.IsArchived = request.Archived;
        company.ArchivedAtUtc = request.Archived ? DateTime.UtcNow : null;
        await _repository.SaveChangesAsync(ct);
        _access.Invalidate(company.Id);

        return BaseResponse.Ok(request.Archived
            ? "Şirkət dayandırıldı — heç kim daxil ola bilməz, data saxlanılır."
            : "Şirkət bərpa olundu.");
    }
}
