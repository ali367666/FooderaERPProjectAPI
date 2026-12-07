using Application.Abstractions.Repositories;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Position.Dtos;
using Application.Positions.Commands.Create;
using Application.Positions.Commands.Delete;
using Application.Positions.Commands.Update;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using PositionEntity = Domain.Entities.Position;

namespace Tests;

public class PositionTests
{
    private readonly IPositionRepository _positions = Substitute.For<IPositionRepository>();
    private readonly IDepartmentRepository _departments = Substitute.For<IDepartmentRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly DepartmentResolver _resolver;
    private readonly PositionEntity _existing = new() { Id = 5, CompanyId = 1, DepartmentId = 3, Name = "Cook" };

    public PositionTests()
    {
        _resolver = new DepartmentResolver(_settings, _departments, _positions);
        _user.CompanyId.Returns(1);
        _positions.DepartmentExistsAsync(3, 1, Arg.Any<CancellationToken>()).Returns(true);
        _positions.DepartmentExistsAsync(4, 1, Arg.Any<CancellationToken>()).Returns(true);
        _positions.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(_existing);
        _positions.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(_existing);
    }

    private Task<Application.Common.Responce.BaseResponse<int>> Create(Action<CreatePositionRequest>? tweak = null)
    {
        var r = new CreatePositionRequest { DepartmentId = 3, Name = " Chef " };
        tweak?.Invoke(r);
        return new CreatePositionCommandHandler(_positions, _user, _audit, NullLogger<CreatePositionCommandHandler>.Instance, _resolver)
            .Handle(new CreatePositionCommand(r), default);
    }

    private Task<Application.Common.Responce.BaseResponse> Update(int id = 5, Action<UpdatePositionRequest>? tweak = null)
    {
        var r = new UpdatePositionRequest { DepartmentId = 3, Name = " Chef " };
        tweak?.Invoke(r);
        return new UpdatePositionCommandHandler(_positions, _user, _audit, NullLogger<UpdatePositionCommandHandler>.Instance, _resolver)
            .Handle(new UpdatePositionCommand(id, r), default);
    }

    private Task<Application.Common.Responce.BaseResponse> Delete(int id = 5)
        => new DeletePositionCommandHandler(_positions, _user, _audit, NullLogger<DeletePositionCommandHandler>.Instance)
            .Handle(new DeletePositionCommand(id), default);

    // ---- create ----

    [Fact]
    public async Task A_position_is_created_in_the_callers_company_with_a_trimmed_name()
    {
        _positions.AddAsync(Arg.Do<PositionEntity>(p => p.Id = 42), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var r = await Create(x => x.CompanyId = 2);

        Assert.True(r.Success);
        Assert.Equal(42, r.Data);
        await _positions.Received(1).AddAsync(Arg.Is<PositionEntity>(p => p.CompanyId == 1 && p.DepartmentId == 3 && p.Name == "Chef"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_may_create_in_another_company()
    {
        _user.IsSuperAdmin.Returns(true);
        _positions.DepartmentExistsAsync(3, 2, Arg.Any<CancellationToken>()).Returns(true);

        await Create(x => x.CompanyId = 2);

        await _positions.Received(1).AddAsync(Arg.Is<PositionEntity>(p => p.CompanyId == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_department_of_another_company_or_a_duplicate_name_is_refused()
    {
        var foreign = await Create(x => x.DepartmentId = 99);
        Assert.False(foreign.Success);
        Assert.Contains("Department", foreign.Message);

        _positions.ExistsByNameAsync(1, 3, "Chef", Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Create()).Success);

        await _positions.DidNotReceive().AddAsync(Arg.Any<PositionEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_the_departments_module_off_the_default_department_is_used()
    {
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = 1, ModuleDepartment = false });
        _departments.GetOrCreateByNameAsync(1, DepartmentResolver.DefaultDepartmentName, Arg.Any<CancellationToken>())
            .Returns(new Department { Id = 77, CompanyId = 1 });
        _positions.DepartmentExistsAsync(77, 1, Arg.Any<CancellationToken>()).Returns(true);

        Assert.True((await Create(x => x.DepartmentId = 0)).Success);

        await _positions.Received(1).AddAsync(Arg.Is<PositionEntity>(p => p.DepartmentId == 77), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_does_not_undo_the_creation()
    {
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));

        Assert.True((await Create()).Success);
    }

    // ---- update ----

    [Fact]
    public async Task Updating_changes_name_department_and_description()
    {
        var r = await Update(tweak: x => { x.DepartmentId = 4; x.Description = "hot line"; });

        Assert.True(r.Success);
        Assert.Equal(("Chef", 4, "hot line"), (_existing.Name, _existing.DepartmentId, _existing.Description));
        _positions.Received(1).Update(_existing);
    }

    [Fact]
    public async Task Updating_a_missing_or_foreign_position_or_into_a_foreign_department_fails()
    {
        Assert.False((await Update(99)).Success);
        Assert.False((await Update(tweak: x => x.DepartmentId = 99)).Success);

        _user.CompanyId.Returns(0);
        Assert.False((await Update()).Success);
        Assert.Equal("Cook", _existing.Name);
    }

    [Fact]
    public async Task A_taken_name_in_the_department_is_refused_but_keeping_the_own_name_is_fine()
    {
        _positions.ExistsByNameAsync(1, 3, "Chef", Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Update()).Success);
        Assert.Equal("Cook", _existing.Name);

        _positions.ExistsByNameAsync(1, 3, "COOK", Arg.Any<CancellationToken>()).Returns(true);
        Assert.True((await Update(tweak: x => x.Name = "COOK")).Success);
    }

    [Fact]
    public async Task With_the_departments_module_off_the_position_keeps_its_department()
    {
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = 1, ModuleDepartment = false });

        Assert.True((await Update(tweak: x => x.DepartmentId = 0)).Success);

        Assert.Equal(3, _existing.DepartmentId);
    }

    [Fact]
    public async Task A_tenant_cannot_move_a_position_to_another_company_but_a_super_admin_can()
    {
        Assert.True((await Update(tweak: x => x.CompanyId = 2)).Success);
        Assert.Equal(1, _existing.CompanyId);

        _user.IsSuperAdmin.Returns(true);
        _positions.DepartmentExistsAsync(3, 2, Arg.Any<CancellationToken>()).Returns(true);
        Assert.True((await Update(tweak: x => x.CompanyId = 2)).Success);
        Assert.Equal(2, _existing.CompanyId);
    }

    [Fact]
    public async Task A_position_that_employees_hold_stays_in_its_company()
    {
        _user.IsSuperAdmin.Returns(true);
        _positions.DepartmentExistsAsync(3, 2, Arg.Any<CancellationToken>()).Returns(true);
        _positions.HasAnyEmployeeAsync(5, Arg.Any<CancellationToken>()).Returns(true);

        Assert.False((await Update(tweak: x => x.CompanyId = 2)).Success);
        Assert.Equal(1, _existing.CompanyId);
        Assert.True((await Update()).Success);                 // renaming it where it is stays possible
    }

    // ---- delete ----

    [Fact]
    public async Task A_super_admin_may_delete_a_position_of_another_company()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(9);

        Assert.True((await Delete()).Success);

        _positions.Received(1).Delete(_existing);
    }

    [Fact]
    public async Task An_unused_position_is_deleted()
    {
        Assert.True((await Delete()).Success);

        _positions.Received(1).Delete(_existing);
        await _positions.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_position_held_by_employees_a_missing_one_or_no_company_context_stops_the_delete()
    {
        _positions.HasAnyEmployeeAsync(5, Arg.Any<CancellationToken>()).Returns(true);
        Assert.Contains("employees", (await Delete()).Message);

        Assert.False((await Delete(99)).Success);

        _user.CompanyId.Returns(0);
        Assert.False((await Delete()).Success);

        _positions.DidNotReceive().Delete(Arg.Any<PositionEntity>());
    }
}
