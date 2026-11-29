using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.EmployeeLeaves.Dtos.Response;
using Domain.Entities;
using MediatR;

namespace Application.EmployeeLeaves.Commands.CreateEmployeeLeave;

public class CreateEmployeeLeaveCommandHandler : IRequestHandler<CreateEmployeeLeaveCommand, EmployeeLeaveResponse>
{
    private readonly IEmployeeLeaveRepository _leaves;
    private readonly IEmployeeRepository _employees;
    private readonly ICurrentUserService _currentUser;

    public CreateEmployeeLeaveCommandHandler(
        IEmployeeLeaveRepository leaves, IEmployeeRepository employees, ICurrentUserService currentUser)
    {
        _leaves = leaves;
        _employees = employees;
        _currentUser = currentUser;
    }

    public async Task<EmployeeLeaveResponse> Handle(CreateEmployeeLeaveCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var request = command.Request;
        var from = request.FromDate.Date;
        var to = request.ToDate.Date;
        if (from == default || to < from)
            throw new BadRequestException("Məzuniyyətin tarixləri yanlışdır.");
        var note = request.Note?.Trim();
        if (note?.Length > 300)
            throw new BadRequestException("Qeyd 300 simvoldan çox ola bilməz.");

        var employee = await _employees.GetByIdAsync(request.EmployeeId, ct);
        if (employee is null || employee.CompanyId != companyId)
            throw new NotFoundException("İşçi tapılmadı.");
        if (await _leaves.OverlapsAsync(employee.Id, from, to, ct))
            throw new BadRequestException("Bu tarixlərdə işçinin artıq məzuniyyəti var.");

        var leave = new EmployeeLeave
        {
            CompanyId = companyId,
            EmployeeId = employee.Id,
            FromDate = from,
            ToDate = to,
            Note = string.IsNullOrEmpty(note) ? null : note
        };
        await _leaves.AddAsync(leave, ct);
        await _leaves.SaveChangesAsync(ct);

        return new EmployeeLeaveResponse(
            leave.Id, employee.Id, $"{employee.FirstName} {employee.LastName}".Trim(), from, to, leave.Note);
    }
}
