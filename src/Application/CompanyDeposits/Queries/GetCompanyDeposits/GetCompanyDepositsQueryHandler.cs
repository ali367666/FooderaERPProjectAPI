using Application.CompanyDeposits.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.CompanyDeposits.Queries.GetCompanyDeposits;

public class GetCompanyDepositsQueryHandler : IRequestHandler<GetCompanyDepositsQuery, CompanyDepositSummaryResponse>
{
    private readonly ICompanyDepositRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public GetCompanyDepositsQueryHandler(ICompanyDepositRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<CompanyDepositSummaryResponse> Handle(GetCompanyDepositsQuery query, CancellationToken cancellationToken)
    {
        var rows = await _repository.GetByCompanyAsync(_currentUserService.CompanyId, cancellationToken);
        var names = await _repository.GetUserNamesAsync(rows.Select(r => r.CreatedByUserId).OfType<int>(), cancellationToken);

        var opening = rows.FirstOrDefault(r => r.IsOpening);
        return new CompanyDepositSummaryResponse
        {
            OpeningAmount = opening?.Amount,
            OpeningAtUtc = opening?.CreatedAtUtc,
            TotalAmount = rows.Sum(r => r.Amount),
            AdditionalAmount = rows.Where(r => !r.IsOpening).Sum(r => r.Amount),
            Entries = rows.Select(r => new CompanyDepositResponse
            {
                Id = r.Id,
                Amount = r.Amount,
                IsOpening = r.IsOpening,
                Note = r.Note,
                CreatedAtUtc = r.CreatedAtUtc,
                CreatedByUserId = r.CreatedByUserId,
                CreatedByUserName = r.CreatedByUserId is { } id && names.TryGetValue(id, out var n) ? n : null,
            }).ToList(),
        };
    }
}
