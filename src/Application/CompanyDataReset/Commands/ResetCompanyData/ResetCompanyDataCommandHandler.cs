using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CompanyDataReset.Dtos.Response;
using MediatR;

namespace Application.CompanyDataReset.Commands.ResetCompanyData;

public class ResetCompanyDataCommandHandler : IRequestHandler<ResetCompanyDataCommand, List<CompanyDataCountResponse>>
{
    private readonly ICompanyDataResetRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public ResetCompanyDataCommandHandler(ICompanyDataResetRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<CompanyDataCountResponse>> Handle(ResetCompanyDataCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var name = await CompanyDataAccess.RequireCompanyAsync(_repository, _currentUser, request.CompanyId, ct);
        if (!string.Equals(request.ConfirmName.Trim(), name.Trim(), StringComparison.Ordinal))
            throw new BadRequestException("Yazdığınız ad şirkətin adı ilə eyni deyil.");

        if (request.Catalogs && !request.Operations
            && (await _repository.CountOperationsAsync(request.CompanyId, ct)).Any(x => x.Count > 0))
            throw new BadRequestException("Soraqçaları silmək üçün əməliyyatlar da silinməlidir — onlar soraqçalara bağlıdır.");

        return await _repository.ResetAsync(request.CompanyId, request.Operations, request.Catalogs, _currentUser.UserId, ct);
    }
}
