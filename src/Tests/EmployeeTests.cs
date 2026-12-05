using Application.Abstractions.Repositories;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Employees.Commands.Create;
using Application.Employees.Commands.Delete;
using Application.Employees.Dtos;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class EmployeeTests
{
    private readonly IEmployeeRepository _emps = Substitute.For<IEmployeeRepository>();
    private readonly IDepartmentRepository _deps = Substitute.For<IDepartmentRepository>();
    private readonly IPositionRepository _positions = Substitute.For<IPositionRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();

    public EmployeeTests()
    {
        _user.CompanyId.Returns(1);
        _deps.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(new Department { Id = 10, CompanyId = 1 });
        _positions.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(new Position { Id = 20, CompanyId = 1, DepartmentId = 10 });
        _restaurants.GetByIdAsync(30, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 30, CompanyId = 1 });
    }

    private CreateEmployeeCommandHandler Handler()
        => new(_emps, _deps, _positions, _restaurants, _users, _user, _audit, NullLogger<CreateEmployeeCommandHandler>.Instance,
            new DepartmentResolver(Substitute.For<ICompanySettingsRepository>(), _deps, _positions), _identity);

    private static CreateEmployeeCommand Cmd(Action<CreateEmployeeRequest>? tweak = null)
    {
        var r = new CreateEmployeeRequest { FirstName = " Ali ", LastName = " Veli ", DepartmentId = 10, PositionId = 20, RestaurantId = 30, HireDate = new DateTime(2026, 1, 1) };
        tweak?.Invoke(r);
        return new CreateEmployeeCommand(r);
    }

    [Fact]
    public async Task An_employee_is_created_active_under_the_callers_company()
    {
        Employee? saved = null;
        await _emps.AddAsync(Arg.Do<Employee>(e => { saved = e; e.Id = 5; }), Arg.Any<CancellationToken>());

        var r = await Handler().Handle(Cmd(), default);

        Assert.True(r.Success);
        Assert.Equal(5, r.Data);
        Assert.Equal("Ali", saved!.FirstName);
        Assert.Equal("Veli", saved.LastName);
        Assert.Equal(1, saved.CompanyId);
        Assert.True(saved.IsActive);
        Assert.Equal(30, saved.RestaurantId);
    }

    [Fact]
    public async Task A_superadmin_creates_under_the_company_of_the_chosen_department()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(0);
        _deps.GetByIdAsync(11, Arg.Any<CancellationToken>()).Returns(new Department { Id = 11, CompanyId = 2 });
        _positions.GetByIdAsync(21, 2, Arg.Any<CancellationToken>()).Returns(new Position { Id = 21, CompanyId = 2, DepartmentId = 11 });
        _restaurants.GetByIdAsync(31, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 31, CompanyId = 2 });

        var r = await Handler().Handle(Cmd(x => { x.DepartmentId = 11; x.PositionId = 21; x.RestaurantId = 31; }), default);

        Assert.True(r.Success);
        await _emps.Received(1).AddAsync(Arg.Is<Employee>(e => e.CompanyId == 2), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("dep")]
    [InlineData("pos")]
    [InlineData("posdep")]
    [InlineData("branch")]
    [InlineData("otherbranch")]
    public async Task Bad_references_are_refused_without_saving(string what)
    {
        switch (what)
        {
            case "dep": _deps.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns((Department?)null); break;
            case "pos": _positions.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns((Position?)null); break;
            case "posdep": _positions.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(new Position { Id = 20, CompanyId = 1, DepartmentId = 99 }); break;
            case "branch": _restaurants.GetByIdAsync(30, Arg.Any<CancellationToken>()).Returns((Restaurant?)null); break;
            case "otherbranch": _restaurants.GetByIdAsync(30, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 30, CompanyId = 2 }); break;
        }

        var r = await Handler().Handle(Cmd(), default);

        Assert.False(r.Success);
        await _emps.DidNotReceive().AddAsync(Arg.Any<Employee>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_duplicate_email_or_phone_is_refused()
    {
        _emps.ExistsByEmailOrPhoneAsync(1, "a@b.az", "050", null, Arg.Any<CancellationToken>()).Returns(true);
        var r = await Handler().Handle(Cmd(x => { x.Email = "a@b.az"; x.PhoneNumber = "050"; }), default);
        Assert.False(r.Success);
        await _emps.DidNotReceive().AddAsync(Arg.Any<Employee>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_linked_user_must_be_of_the_company_and_free()
    {
        _users.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(new User { Id = 7, CompanyId = 2 });
        Assert.False((await Handler().Handle(Cmd(x => x.UserId = 7), default)).Success);

        _users.GetByIdAsync(8, Arg.Any<CancellationToken>()).Returns(new User { Id = 8, CompanyId = 1 });
        _emps.ExistsByUserIdAsync(8, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Handler().Handle(Cmd(x => x.UserId = 8), default)).Success);

        _users.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(new User { Id = 9, CompanyId = 1 });
        Assert.True((await Handler().Handle(Cmd(x => x.UserId = 9), default)).Success);
        await _emps.Received(1).AddAsync(Arg.Any<Employee>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_undo_the_creation()
    {
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));
        Assert.True((await Handler().Handle(Cmd(), default)).Success);
    }

    private DeleteEmployeeCommandHandler Deleter()
        => new(_emps, _user, _audit, NullLogger<DeleteEmployeeCommandHandler>.Instance);

    [Fact]
    public async Task Deleting_removes_an_employee_of_the_callers_company_only()
    {
        var e = new Employee { Id = 4, CompanyId = 1, FirstName = "A", LastName = "B" };
        _emps.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(e);

        var ok = await Deleter().Handle(new DeleteEmployeeCommand(4), default);
        Assert.True(ok.Success);
        _emps.Received(1).Delete(e);

        var missing = await Deleter().Handle(new DeleteEmployeeCommand(5), default);
        Assert.False(missing.Success);
    }

    [Fact]
    public async Task A_superadmin_can_delete_any_companys_employee()
    {
        _user.IsSuperAdmin.Returns(true);
        var e = new Employee { Id = 4, CompanyId = 9, FirstName = "A", LastName = "B" };
        _emps.GetByIdAsync(4, Arg.Any<CancellationToken>()).Returns(e);

        Assert.True((await Deleter().Handle(new DeleteEmployeeCommand(4), default)).Success);
        _emps.Received(1).Delete(e);
    }
}
