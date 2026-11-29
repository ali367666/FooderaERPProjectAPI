using Application.CompanySettings.Dtos.Response;
using Application.Common.Interfaces;
using MediatR;

namespace Application.CompanySettings.Queries.GetCompanyPaymentBanks;

public class GetCompanyPaymentBanksQueryHandler : IRequestHandler<GetCompanyPaymentBanksQuery, List<PaymentBankStatusResponse>>
{
    private readonly IPaymentBankProvisioner _banks;
    private readonly ICurrentUserService _currentUser;

    public GetCompanyPaymentBanksQueryHandler(IPaymentBankProvisioner banks, ICurrentUserService currentUser)
    {
        _banks = banks;
        _currentUser = currentUser;
    }

    public async Task<List<PaymentBankStatusResponse>> Handle(GetCompanyPaymentBanksQuery request, CancellationToken ct)
    {
        if (!_currentUser.IsSuperAdmin)
            throw new Application.Common.Exceptions.BadRequestException("Bu əməliyyat yalnız SuperAdmin üçündür.");
        return (await _banks.GetAsync(request.CompanyId, ct)).Select(b => new PaymentBankStatusResponse(b.Name, b.Enabled)).ToList();
    }
}
