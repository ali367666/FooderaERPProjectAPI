using Application.Common.Interfaces;
using Application.Common.Responce;
using MediatR;

namespace Application.CompanySettings.Commands.SetPaymentBanks;

public class SetCompanyPaymentBanksCommandHandler : IRequestHandler<SetCompanyPaymentBanksCommand, BaseResponse>
{
    private readonly ICompanyRepository _companyRepository;
    private readonly IPaymentBankProvisioner _banks;
    private readonly ICurrentUserService _currentUser;

    public SetCompanyPaymentBanksCommandHandler(ICompanyRepository companyRepository, IPaymentBankProvisioner banks, ICurrentUserService currentUser)
    {
        _companyRepository = companyRepository;
        _banks = banks;
        _currentUser = currentUser;
    }

    public async Task<BaseResponse> Handle(SetCompanyPaymentBanksCommand request, CancellationToken ct)
    {
        if (!_currentUser.IsSuperAdmin)
            return BaseResponse.Fail("Bu əməliyyat yalnız SuperAdmin üçündür.");
        if (!await _companyRepository.TenantExistsAsync(request.CompanyId, ct))
            return BaseResponse.Fail("Company tapılmadı.");

        await _banks.SetAsync(request.CompanyId, request.Names ?? new List<string>(), ct);
        return BaseResponse.Ok("Banklar yadda saxlanıldı.");
    }
}
