using Application.Abstractions.Repositories;
using Application.Common.Interfaces;
using Application.Departments.Dtos.Response;
using MediatR;

namespace Application.Departments.Queries.GetDepartmentCards;

public class GetDepartmentCardsQueryHandler : IRequestHandler<GetDepartmentCardsQuery, DepartmentCards>
{
    private readonly IDepartmentRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetDepartmentCardsQueryHandler(IDepartmentRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<DepartmentCards> Handle(GetDepartmentCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, ct);
}
