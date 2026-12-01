using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Dtos.Response;
using Application.Reports;
using MediatR;

namespace Application.Orders.Queries.GetOrderCards;

public class GetOrderCardsQueryHandler : IRequestHandler<GetOrderCardsQuery, OrderCards>
{
    private readonly IOrderRepository _repository;
    private readonly ICompanySettingsRepository _settings;
    private readonly ICurrentUserService _currentUser;

    public GetOrderCardsQueryHandler(IOrderRepository repository, ICompanySettingsRepository settings, ICurrentUserService currentUser)
    {
        _repository = repository;
        _settings = settings;
        _currentUser = currentUser;
    }

    public async Task<OrderCards> Handle(GetOrderCardsQuery query, CancellationToken ct)
    {
        var dayStart = ReportPeriodResolver.DayStartFor(await _settings.GetByCompanyIdAsync(_currentUser.CompanyId, ct));
        var todayFromUtc = BusinessTime.ToUtc((BusinessTime.Now - dayStart).Date + dayStart);
        return await _repository.GetCardsAsync(_currentUser.CompanyId, query.RestaurantId, todayFromUtc, ct);
    }
}
