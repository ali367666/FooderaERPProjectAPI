using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.StockMovements.Dtos.Response;
using MediatR;

namespace Application.StockMovements.Queries.GetStockMovementCards;

public class GetStockMovementCardsQueryHandler : IRequestHandler<GetStockMovementCardsQuery, StockMovementCards>
{
    private readonly IStockMovementRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStockMovementCardsQueryHandler(IStockMovementRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<StockMovementCards> Handle(GetStockMovementCardsQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;
        var todayFromUtc = BusinessTime.ToUtc((BusinessTime.Now - ReportPeriodResolver.DayStart).Date + ReportPeriodResolver.DayStart);
        return _repository.GetCardsAsync(_currentUser.CompanyId, fromUtc, toUtc, todayFromUtc, ct);
    }
}
