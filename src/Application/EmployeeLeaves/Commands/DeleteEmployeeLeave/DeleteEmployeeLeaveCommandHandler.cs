using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.EmployeeLeaves.Commands.DeleteEmployeeLeave;

public class DeleteEmployeeLeaveCommandHandler : IRequestHandler<DeleteEmployeeLeaveCommand>
{
    private readonly IEmployeeLeaveRepository _leaves;
    private readonly ICurrentUserService _currentUser;

    public DeleteEmployeeLeaveCommandHandler(IEmployeeLeaveRepository leaves, ICurrentUserService currentUser)
    {
        _leaves = leaves;
        _currentUser = currentUser;
    }

    public async Task Handle(DeleteEmployeeLeaveCommand command, CancellationToken ct)
    {
        var leave = await _leaves.GetByIdAsync(command.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Məzuniyyət tapılmadı.");
        _leaves.Remove(leave);
        await _leaves.SaveChangesAsync(ct);
    }
}
