using Application.Employees.Dtos.Response;
using MediatR;

namespace Application.Employees.Queries.GetEmployeeCards;

public record GetEmployeeCardsQuery() : IRequest<EmployeeCards>;
