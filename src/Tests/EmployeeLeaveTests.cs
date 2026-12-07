using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.EmployeeLeaves.Commands.CreateEmployeeLeave;
using Application.EmployeeLeaves.Commands.DeleteEmployeeLeave;
using Application.EmployeeLeaves.Dtos.Request;
using Domain.Entities;
using NSubstitute;
using Xunit;

namespace Tests;

public class EmployeeLeaveTests
{
    private static (CreateEmployeeLeaveCommandHandler Handler, IEmployeeLeaveRepository Leaves) Build(Employee? employee, bool overlaps = false)
    {
        var leaves = Substitute.For<IEmployeeLeaveRepository>();
        leaves.OverlapsAsync(Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(overlaps);
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(employee);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        return (new CreateEmployeeLeaveCommandHandler(leaves, employees, user), leaves);
    }

    private static Employee Emp(int companyId = 1) => new() { Id = 8, CompanyId = companyId, FirstName = "Ali", LastName = "Veli" };

    private static CreateEmployeeLeaveCommand Cmd(DateTime? from = null, DateTime? to = null, string? note = " rest ") => new(new SaveEmployeeLeaveRequest
    {
        EmployeeId = 8, FromDate = from ?? new DateTime(2026, 12, 10, 14, 0, 0), ToDate = to ?? new DateTime(2026, 12, 15, 9, 0, 0), Note = note
    });

    [Fact]
    public async Task A_leave_is_saved_for_the_whole_days_with_a_trimmed_note()
    {
        var (handler, leaves) = Build(Emp());

        var response = await handler.Handle(Cmd(), default);

        await leaves.Received(1).AddAsync(
            Arg.Is<EmployeeLeave>(l => l.CompanyId == 1 && l.EmployeeId == 8 && l.FromDate == new DateTime(2026, 12, 10) && l.ToDate == new DateTime(2026, 12, 15) && l.Note == "rest"),
            Arg.Any<CancellationToken>());
        await leaves.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal("Ali Veli", response.EmployeeName);
    }

    [Fact]
    public async Task A_one_day_leave_is_allowed()
    {
        var (handler, leaves) = Build(Emp());
        await handler.Handle(Cmd(new DateTime(2026, 12, 10), new DateTime(2026, 12, 10)), default);
        await leaves.Received(1).AddAsync(Arg.Any<EmployeeLeave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_end_cannot_be_before_the_start()
    {
        var (handler, leaves) = Build(Emp());
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd(new DateTime(2026, 12, 15), new DateTime(2026, 12, 10)), default));
        await leaves.DidNotReceive().AddAsync(Arg.Any<EmployeeLeave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_note_over_300_characters_is_refused()
    {
        var (handler, _) = Build(Emp());
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd(note: new string('x', 301)), default));
    }

    [Fact]
    public async Task A_blank_note_is_stored_as_nothing()
    {
        var (handler, leaves) = Build(Emp());
        await handler.Handle(Cmd(note: "   "), default);
        await leaves.Received(1).AddAsync(Arg.Is<EmployeeLeave>(l => l.Note == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_employee_of_another_company_or_a_missing_one_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Build(Emp(companyId: 2)).Handler.Handle(Cmd(), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Build(null).Handler.Handle(Cmd(), default));
    }

    [Fact]
    public async Task Overlapping_an_existing_leave_is_refused()
    {
        var (handler, leaves) = Build(Emp(), overlaps: true);
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd(), default));
        await leaves.DidNotReceive().AddAsync(Arg.Any<EmployeeLeave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deleting_removes_only_a_leave_of_the_callers_company()
    {
        var leave = new EmployeeLeave { Id = 4, CompanyId = 1 };
        var leaves = Substitute.For<IEmployeeLeaveRepository>();
        leaves.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(leave);
        leaves.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns((EmployeeLeave?)null);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        var handler = new DeleteEmployeeLeaveCommandHandler(leaves, user);

        await handler.Handle(new DeleteEmployeeLeaveCommand(4), default);
        leaves.Received(1).Remove(leave);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new DeleteEmployeeLeaveCommand(5), default));
    }
}
