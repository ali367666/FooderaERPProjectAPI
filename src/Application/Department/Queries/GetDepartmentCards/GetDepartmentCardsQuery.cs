using Application.Departments.Dtos.Response;
using MediatR;

namespace Application.Departments.Queries.GetDepartmentCards;

public record GetDepartmentCardsQuery() : IRequest<DepartmentCards>;
