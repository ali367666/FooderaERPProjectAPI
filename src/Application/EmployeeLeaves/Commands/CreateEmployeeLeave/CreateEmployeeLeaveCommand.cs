using Application.EmployeeLeaves.Dtos.Request;
using Application.EmployeeLeaves.Dtos.Response;
using MediatR;

namespace Application.EmployeeLeaves.Commands.CreateEmployeeLeave;

public record CreateEmployeeLeaveCommand(SaveEmployeeLeaveRequest Request) : IRequest<EmployeeLeaveResponse>;
