using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Kitchen.Dtos.Response;
using Application.Reports;
using MediatR;

namespace Application.Kitchen.Queries.GetKitchenCards;

public class GetKitchenCardsQueryHandler : IRequestHandler<GetKitchenCardsQuery, KitchenCards>
{
    private readonly IOrderLineRepository _repository;
    private readonly ICompanySettingsRepository _settings;
    private readonly ICurrentUserService _currentUser;

    public GetKitchenCardsQueryHandler(IOrderLineRepository repository, ICompanySettingsRepository settings, ICurrentUserService currentUser)
    {
        _repository = repository;
        _settings = settings;
        _currentUser = currentUser;
    }

    public async Task<KitchenCards> Handle(GetKitchenCardsQuery query, CancellationToken ct)
    {
        var dayStart = ReportPeriodResolver.DayStartFor(await _settings.GetByCompanyIdAsync(_currentUser.CompanyId, ct));
        var todayFromUtc = BusinessTime.ToUtc((BusinessTime.Now - dayStart).Date + dayStart);
        return await _repository.GetKitchenCardsAsync(_currentUser.CompanyId, query.RestaurantId, todayFromUtc, ct);
    }
}
