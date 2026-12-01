using Application.EmployeeLeaves.Dtos.Response;
using MediatR;

namespace Application.EmployeeLeaves.Queries.GetEmployeeLeaves;

public record GetEmployeeLeavesQuery(int? EmployeeId) : IRequest<List<EmployeeLeaveResponse>>;
