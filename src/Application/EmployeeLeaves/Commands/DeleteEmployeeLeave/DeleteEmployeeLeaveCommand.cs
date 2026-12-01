using MediatR;

namespace Application.EmployeeLeaves.Commands.DeleteEmployeeLeave;

public record DeleteEmployeeLeaveCommand(int Id) : IRequest;
