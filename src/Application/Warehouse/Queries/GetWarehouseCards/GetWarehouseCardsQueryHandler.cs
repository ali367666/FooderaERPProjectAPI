using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Warehouse.Dtos.Response;
using MediatR;

namespace Application.Warehouse.Queries.GetWarehouseCards;

public class GetWarehouseCardsQueryHandler : IRequestHandler<GetWarehouseCardsQuery, WarehouseCards>
{
    private readonly IWarehouseRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetWarehouseCardsQueryHandler(IWarehouseRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<WarehouseCards> Handle(GetWarehouseCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
