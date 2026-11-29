using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.WarehouseStock.Dtos.Response;
using MediatR;

namespace Application.WarehouseStock.Queries.GetWarehouseDocumentCards;

public class GetWarehouseDocumentCardsQueryHandler : IRequestHandler<GetWarehouseDocumentCardsQuery, WarehouseDocumentCards>
{
    private readonly IWarehouseStockDocumentRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetWarehouseDocumentCardsQueryHandler(IWarehouseStockDocumentRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<WarehouseDocumentCards> Handle(GetWarehouseDocumentCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
