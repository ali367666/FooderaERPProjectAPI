using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Employees.Dtos.Response;
using MediatR;

namespace Application.Employees.Queries.GetEmployeeCards;

public class GetEmployeeCardsQueryHandler : IRequestHandler<GetEmployeeCardsQuery, EmployeeCards>
{
    private readonly IEmployeeRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetEmployeeCardsQueryHandler(IEmployeeRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public Task<EmployeeCards> Handle(GetEmployeeCardsQuery query, CancellationToken ct)
        => _repository.GetCardsAsync(_currentUser.CompanyId, BusinessTime.Now.Date, ct);
}
