using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StockPurchase.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StockPurchase.Queries.GetStockPurchaseCards;

public class GetStockPurchaseCardsQueryHandler : IRequestHandler<GetStockPurchaseCardsQuery, StockPurchaseCards>
{
    private readonly IStockPurchaseRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStockPurchaseCardsQueryHandler(IStockPurchaseRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<StockPurchaseCards> Handle(GetStockPurchaseCardsQuery query, CancellationToken ct)
    {
        var rows = (await _repository.GetAllAsync(ct))
            .Where(p => p.CompanyId == _currentUser.CompanyId)
            .Select(p => (p.Status, Figures: StockPurchaseMapper.ToResponse(p, new Dictionary<int, string>())))
            .ToList();
        var completed = rows.Where(r => r.Status == StockPurchaseStatus.Completed).Select(r => r.Figures).ToList();
        var undecided = rows.Count(r =>
            r.Status is StockPurchaseStatus.Draft or StockPurchaseStatus.Pending or StockPurchaseStatus.Approved);

        // The same figures the purchase list shows, added up.
        return new StockPurchaseCards(
            completed.Sum(r => r.NetTotalAzn),
            completed.Sum(r => r.PaidAmountAzn),
            completed.Sum(r => r.RemainingAzn),
            undecided + completed.Count(r => r.RemainingAzn > 0));
    }
}
