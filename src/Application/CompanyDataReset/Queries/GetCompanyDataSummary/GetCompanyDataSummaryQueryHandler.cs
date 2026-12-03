using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CompanyDataReset.Dtos.Response;
using MediatR;

namespace Application.CompanyDataReset.Queries.GetCompanyDataSummary;

public class GetCompanyDataSummaryQueryHandler : IRequestHandler<GetCompanyDataSummaryQuery, CompanyDataSummaryResponse>
{
    private readonly ICompanyDataResetRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetCompanyDataSummaryQueryHandler(ICompanyDataResetRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<CompanyDataSummaryResponse> Handle(GetCompanyDataSummaryQuery query, CancellationToken ct)
    {
        var name = await CompanyDataAccess.RequireCompanyAsync(_repository, _currentUser, query.CompanyId, ct);
        return new CompanyDataSummaryResponse
        {
            CompanyId = query.CompanyId,
            CompanyName = name,
            Operations = await _repository.CountOperationsAsync(query.CompanyId, ct),
            Catalogs = await _repository.CountCatalogsAsync(query.CompanyId, ct),
        };
    }
}
