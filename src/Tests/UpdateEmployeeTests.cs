using Application.Abstractions.Repositories;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Employees.Commands.Update;
using Application.Employees.Dtos;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class UpdateEmployeeTests
{
    private readonly IEmployeeRepository _emps = Substitute.For<IEmployeeRepository>();
    private readonly IDepartmentRepository _deps = Substitute.For<IDepartmentRepository>();
    private readonly IPositionRepository _positions = Substitute.For<IPositionRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly Employee _employee = new() { Id = 4, CompanyId = 1, FirstName = "Old", LastName = "Name", DepartmentId = 10, PositionId = 20, RestaurantId = 30, IsActive = true };

    public UpdateEmployeeTests()
    {
        _user.CompanyId.Returns(1);
        _emps.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(_employee);
        _deps.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(new Department { Id = 10, CompanyId = 1 });
        _positions.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(new Position { Id = 20, CompanyId = 1, DepartmentId = 10 });
        _positions.GetByIdAsync(21, 1, Arg.Any<CancellationToken>()).Returns(new Position { Id = 21, CompanyId = 1, DepartmentId = 10 });
        _restaurants.GetByIdAsync(30, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 30, CompanyId = 1 });
    }

    private Task<Application.Common.Responce.BaseResponse> Run(int id = 4, Action<UpdateEmployeeRequest>? tweak = null)
    {
        var r = new UpdateEmployeeRequest { FirstName = " New ", LastName = " Person ", DepartmentId = 10, PositionId = 20, RestaurantId = 30, HireDate = new DateTime(2026, 2, 2) };
        tweak?.Invoke(r);
        var h = new UpdateEmployeeCommandHandler(_emps, _deps, _positions, _restaurants, _user, Substitute.For<IAuditLogService>(),
            NullLogger<UpdateEmployeeCommandHandler>.Instance,
            new DepartmentResolver(Substitute.For<ICompanySettingsRepository>(), _deps, _positions), _identity);
        return h.Handle(new UpdateEmployeeCommand(id, r), default);
    }

    [Fact]
    public async Task Updating_changes_the_employee_and_saves()
    {
        var r = await Run(tweak: x => x.PositionId = 21);

        Assert.True(r.Success);
        Assert.Equal("New", _employee.FirstName);
        Assert.Equal("Person", _employee.LastName);
        Assert.Equal(21, _employee.PositionId);
        Assert.Equal(new DateTime(2026, 2, 2), _employee.HireDate);
        _emps.Received(1).Update(_employee);
        await _emps.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_employee_of_another_company_is_not_found_for_a_tenant_admin()
    {
        var r = await Run(id: 99);
        Assert.False(r.Success);
        _emps.DidNotReceive().Update(Arg.Any<Employee>());
    }

    [Theory]
    [InlineData("dep")]
    [InlineData("pos")]
    [InlineData("posdep")]
    [InlineData("dup")]
    [InlineData("branch")]
    public async Task Bad_input_is_refused_and_nothing_changes(string what)
    {
        switch (what)
        {
            case "dep": _deps.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns((Department?)null); break;
            case "pos": _positions.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns((Position?)null); break;
            case "posdep": _positions.GetByIdAsync(20, 1, Arg.Any<CancellationToken>()).Returns(new Position { Id = 20, CompanyId = 1, DepartmentId = 99 }); break;
            case "dup": _emps.ExistsByEmailOrPhoneAsync(1, Arg.Any<string?>(), Arg.Any<string?>(), 4, Arg.Any<CancellationToken>()).Returns(true); break;
            case "branch": _restaurants.GetByIdAsync(30, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 30, CompanyId = 2 }); break;
        }

        var r = await Run();

        Assert.False(r.Success);
        Assert.Equal("Old", _employee.FirstName);
        _emps.DidNotReceive().Update(Arg.Any<Employee>());
    }
}
