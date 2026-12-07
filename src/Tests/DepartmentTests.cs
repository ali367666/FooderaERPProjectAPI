using Application.Abstractions.Repositories;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Departments.Commands.Create;
using Application.Departments.Commands.Delete;
using Application.Departments.Commands.Update;
using Application.Departments.Dtos;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class DepartmentTests
{
    private readonly IDepartmentRepository _departments = Substitute.For<IDepartmentRepository>();
    private readonly IPositionRepository _positions = Substitute.For<IPositionRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly DepartmentResolver _resolver;
    private readonly Department _existing = new() { Id = 5, CompanyId = 1, Name = "Kitchen", IsActive = true, Description = "d" };

    public DepartmentTests()
    {
        _resolver = new DepartmentResolver(_settings, _departments, _positions);
        _user.CompanyId.Returns(1);
        _user.IsSuperAdmin.Returns(false);
        _departments.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(_existing);
        _departments.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(_existing);
    }

    private void ModuleOff(int company = 1)
        => _settings.GetByCompanyIdAsync(company, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = company, ModuleDepartment = false });

    private Task<Application.Common.Responce.BaseResponse<Application.Departments.Dtos.DepartmentResponse>> Create(Action<CreateDepartmentRequest>? tweak = null)
    {
        var r = new CreateDepartmentRequest { Name = " Bar ", Description = " cold " };
        tweak?.Invoke(r);
        return new CreateDepartmentCommandHandler(_departments, _user, _audit, NullLogger<CreateDepartmentCommandHandler>.Instance, _resolver)
            .Handle(new CreateDepartmentCommand(r), default);
    }

    private Task<Application.Common.Responce.BaseResponse<Application.Departments.Dtos.DepartmentResponse>> Update(
        int id = 5, int companyId = 0, Action<UpdateDepartmentRequest>? tweak = null)
    {
        var r = new UpdateDepartmentRequest { Name = " Kitchen 2 ", Description = " hot " };
        tweak?.Invoke(r);
        return new UpdateDepartmentCommandHandler(_departments, _user, _audit, NullLogger<UpdateDepartmentCommandHandler>.Instance, _resolver)
            .Handle(new UpdateDepartmentCommand(id, companyId, r), default);
    }

    private Task<Application.Common.Responce.BaseResponse> Delete(int id = 5, int companyId = 0)
        => new DeleteDepartmentCommandHandler(_departments, _user, _audit, NullLogger<DeleteDepartmentCommandHandler>.Instance, _resolver)
            .Handle(new DeleteDepartmentCommand(id, companyId), default);

    // ---- create ----

    [Fact]
    public async Task A_department_is_created_in_the_callers_company_with_trimmed_fields()
    {
        var r = await Create(x => x.CompanyId = 2);

        Assert.True(r.Success);
        Assert.Equal(("Bar", "cold", true, 1), (r.Data!.Name, r.Data.Description, r.Data.IsActive, r.Data.CompanyId));
        await _departments.Received(1).AddAsync(Arg.Is<Department>(d => d.CompanyId == 1), Arg.Any<CancellationToken>());
        await _departments.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_may_choose_the_company_but_needs_one()
    {
        _user.IsSuperAdmin.Returns(true);

        Assert.Equal(2, (await Create(x => x.CompanyId = 2)).Data!.CompanyId);

        _user.CompanyId.Returns(0);
        Assert.False((await Create()).Success);
    }

    [Fact]
    public async Task A_blank_or_duplicate_name_or_a_switched_off_module_is_refused()
    {
        Assert.False((await Create(x => x.Name = "  ")).Success);

        _departments.ExistsByNameAsync(1, "Bar", Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Create()).Success);

        ModuleOff();
        var r = await Create(x => x.Name = "Other");
        Assert.Equal(DepartmentResolver.ModuleOffMessage, r.Message);
        await _departments.DidNotReceive().AddAsync(Arg.Any<Department>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_does_not_undo_the_creation()
    {
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));

        Assert.True((await Create()).Success);
    }

    // ---- update ----

    [Fact]
    public async Task Updating_changes_the_fields_and_keeps_the_active_flag_when_not_sent()
    {
        var r = await Update();

        Assert.True(r.Success);
        Assert.Equal(("Kitchen 2", "hot", true), (_existing.Name, _existing.Description, _existing.IsActive));
        _departments.Received(1).Update(_existing);

        await Update(tweak: x => x.IsActive = false);
        Assert.False(_existing.IsActive);
    }

    [Fact]
    public async Task Updating_refuses_a_blank_or_taken_name_a_missing_or_foreign_department_and_a_switched_off_module()
    {
        Assert.False((await Update(tweak: x => x.Name = " ")).Success);
        Assert.False((await Update(99)).Success);

        _departments.ExistsByNameAsync(1, "Kitchen 2", Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Update()).Success);
        Assert.Equal("Kitchen", _existing.Name);

        _departments.ExistsByNameAsync(1, "Kitchen 2", Arg.Any<CancellationToken>()).Returns(false);
        ModuleOff();
        Assert.Equal(DepartmentResolver.ModuleOffMessage, (await Update()).Message);
        Assert.Equal("Kitchen", _existing.Name);
    }

    [Fact]
    public async Task Keeping_the_same_name_in_another_case_is_not_a_duplicate()
    {
        _departments.ExistsByNameAsync(1, "KITCHEN", Arg.Any<CancellationToken>()).Returns(true);

        Assert.True((await Update(tweak: x => x.Name = "KITCHEN")).Success);
        Assert.Equal("KITCHEN", _existing.Name);
    }

    [Fact]
    public async Task A_tenant_cannot_move_a_department_but_a_super_admin_can()
    {
        Assert.Equal(1, (await Update(companyId: 2)).Data!.CompanyId);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(2, (await Update(companyId: 2)).Data!.CompanyId);
        Assert.Equal(2, _existing.CompanyId);
    }

    // ---- delete ----

    [Fact]
    public async Task An_unused_department_is_deleted()
    {
        var r = await Delete();

        Assert.True(r.Success);
        _departments.Received(1).Delete(_existing);
        await _departments.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_department_with_positions_or_employees_cannot_be_deleted()
    {
        _departments.HasAnyPositionAsync(5, Arg.Any<CancellationToken>()).Returns(true);
        Assert.Contains("position", (await Delete()).Message);

        _departments.HasAnyPositionAsync(5, Arg.Any<CancellationToken>()).Returns(false);
        _departments.HasAnyEmployeeAsync(5, Arg.Any<CancellationToken>()).Returns(true);
        Assert.Contains("employee", (await Delete()).Message);

        _departments.DidNotReceive().Delete(Arg.Any<Department>());
    }

    [Fact]
    public async Task Deleting_a_missing_or_foreign_department_or_with_the_module_off_fails()
    {
        Assert.False((await Delete(99)).Success);
        Assert.False((await Delete(7)).Success);                // 7 belongs to another company: not found for a tenant

        ModuleOff();
        Assert.Equal(DepartmentResolver.ModuleOffMessage, (await Delete()).Message);
        _departments.DidNotReceive().Delete(Arg.Any<Department>());
    }

    [Fact]
    public async Task A_super_admin_deletes_in_the_company_named_in_the_request()
    {
        _user.IsSuperAdmin.Returns(true);
        _departments.GetByIdAsync(6, 2, Arg.Any<CancellationToken>()).Returns(new Department { Id = 6, CompanyId = 2 });

        Assert.True((await Delete(6, 2)).Success);
    }
}
