using Application.Common.Interfaces;
using Application.Common.Responce;
using MediatR;

namespace Application.CompanySettings.Commands.SetStoreCorrections;

public class SetStoreCorrectionsCommandHandler : IRequestHandler<SetStoreCorrectionsCommand, BaseResponse>
{
    private readonly ICompanyRepository _companyRepository;
    private readonly ICompanySettingsRepository _settings;
    private readonly ICurrentUserService _currentUser;

    public SetStoreCorrectionsCommandHandler(ICompanyRepository companyRepository, ICompanySettingsRepository settings, ICurrentUserService currentUser)
    {
        _companyRepository = companyRepository;
        _settings = settings;
        _currentUser = currentUser;
    }

    public async Task<BaseResponse> Handle(SetStoreCorrectionsCommand request, CancellationToken ct)
    {
        if (!_currentUser.IsSuperAdmin)
            return BaseResponse.Fail("Bu əməliyyat yalnız SuperAdmin üçündür.");
        if (!await _companyRepository.TenantExistsAsync(request.CompanyId, ct))
            return BaseResponse.Fail("Company tapılmadı.");

        var settings = await _settings.GetByCompanyIdAsync(request.CompanyId, ct);
        if (settings is null)
        {
            settings = new Domain.Entities.CompanySettings { CompanyId = request.CompanyId };
            await _settings.AddAsync(settings, ct);
        }

        settings.StoreCorrectionsAllowed = request.Allowed;
        await _settings.SaveChangesAsync(ct);
        return BaseResponse.Ok(request.Allowed ? "Çek və alış düzəlişləri icazə verildi." : "Çek və alış düzəlişləri bağlandı.");
    }
}
