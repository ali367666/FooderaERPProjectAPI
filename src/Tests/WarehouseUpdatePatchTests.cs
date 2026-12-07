using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Warehouse.Commands.Patch;
using Application.Warehouse.Commands.Update;
using Application.Warehouse.Dtos.Request;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class WarehouseUpdatePatchTests
{
    private readonly IWarehouseRepository _warehouses = Substitute.For<IWarehouseRepository>();
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IEmployeeRepository _employees = Substitute.For<IEmployeeRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly Warehouse _existing = new() { Id = 5, CompanyId = 1, Name = "Old", Type = WarehouseType.HeadOffice, IsActive = true, Address = "Old street" };

    public WarehouseUpdatePatchTests()
    {
        _user.CompanyId.Returns(1);
        _companies.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(new Company { Id = 1 });
        _warehouses.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(_existing);
        _warehouses.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 6, CompanyId = 2 });
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 2, CompanyId = 1 });
        _restaurants.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 3, CompanyId = 2 });
        _users.GetByIdAsync(8, Arg.Any<CancellationToken>()).Returns(new User { Id = 8, CompanyId = 1 });
        _users.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(new User { Id = 9, CompanyId = 2 });
        _employees.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 4, CompanyId = 1 });
    }

    private Task<Application.Common.Responce.BaseResponse> Update(int id = 5, Action<UpdateWarehouseRequest>? tweak = null)
    {
        var r = new UpdateWarehouseRequest { Name = " New ", Type = WarehouseType.Restaurant, CompanyId = 1 };
        tweak?.Invoke(r);
        return new UpdateWarehouseCommandHandler(_warehouses, _companies, _restaurants, _users, _employees, _audit,
            NullLogger<UpdateWarehouseCommandHandler>.Instance, _user).Handle(new UpdateWarehouseCommand(id, r), default);
    }

    private Task<Application.Common.Responce.BaseResponse> Patch(int id = 5, Action<PatchWarehouseRequest>? tweak = null)
    {
        var r = new PatchWarehouseRequest();
        tweak?.Invoke(r);
        return new PatchWarehouseCommandHandler(_warehouses, _restaurants, _users, _audit,
            NullLogger<PatchWarehouseCommandHandler>.Instance, _user).Handle(new PatchWarehouseCommand(id, r), default);
    }

    // ---- update ----

    [Fact]
    public async Task Updating_changes_the_warehouse_and_keeps_the_active_flag_and_address_when_not_sent()
    {
        var r = await Update(tweak: x => { x.RestaurantId = 2; x.ResponsibleEmployeeId = 4; x.DriverUserId = 8; });

        Assert.True(r.Success);
        Assert.Equal(("New", WarehouseType.Restaurant, 2, 4, 8, true, "Old street"),
            (_existing.Name, _existing.Type, _existing.RestaurantId, _existing.ResponsibleEmployeeId, _existing.DriverUserId, _existing.IsActive, _existing.Address));
        await _warehouses.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_refuses_a_missing_or_foreign_warehouse_and_a_missing_company()
    {
        Assert.False((await Update(99)).Success);
        Assert.False((await Update(6)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.False((await Update(tweak: x => x.CompanyId = 77)).Success);
        Assert.Equal("Old", _existing.Name);
    }

    [Fact]
    public async Task Updating_refuses_a_foreign_branch_driver_or_responsible_employee()
    {
        Assert.False((await Update(tweak: x => x.RestaurantId = 3)).Success);
        Assert.False((await Update(tweak: x => x.RestaurantId = 99)).Success);
        Assert.False((await Update(tweak: x => x.DriverUserId = 9)).Success);
        Assert.False((await Update(tweak: x => x.DriverUserId = 99)).Success);
        Assert.False((await Update(tweak: x => x.ResponsibleEmployeeId = 99)).Success);

        Assert.Equal("Old", _existing.Name);
        await _warehouses.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_refuses_a_taken_name_but_not_the_warehouses_own_name_in_another_case()
    {
        _warehouses.ExistsByNameAsync("New", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Update()).Success);

        _warehouses.ExistsByNameAsync("OLD", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.True((await Update(tweak: x => x.Name = "OLD")).Success);
    }

    // ---- patch ----

    [Fact]
    public async Task Patching_changes_only_what_was_sent()
    {
        var r = await Patch(tweak: x => { x.Name = " Cold store "; x.IsActive = false; });

        Assert.True(r.Success);
        Assert.Equal(("Cold store", WarehouseType.HeadOffice, false, "Old street"), (_existing.Name, _existing.Type, _existing.IsActive, _existing.Address));
    }

    [Fact]
    public async Task Patching_sets_and_clears_the_branch_and_the_driver()
    {
        await Patch(tweak: x => { x.RestaurantId = 2; x.DriverUserId = 8; });
        Assert.Equal((2, 8), (_existing.RestaurantId, _existing.DriverUserId));

        await Patch(tweak: x => { x.RestaurantId = 0; x.DriverUserId = 0; });
        Assert.Equal((null, null), (_existing.RestaurantId, _existing.DriverUserId));
    }

    [Fact]
    public async Task Patching_refuses_a_missing_or_foreign_warehouse()
    {
        Assert.False((await Patch(99, x => x.Name = "x")).Success);
        Assert.False((await Patch(6, x => x.Name = "x")).Success);
    }

    [Fact]
    public async Task Patching_refuses_a_foreign_branch_or_driver_and_a_taken_name_and_changes_nothing()
    {
        Assert.False((await Patch(tweak: x => { x.Name = "Changed"; x.Type = WarehouseType.Restaurant; x.RestaurantId = 3; })).Success);
        Assert.False((await Patch(tweak: x => { x.Name = "Changed"; x.DriverUserId = 9; })).Success);
        Assert.False((await Patch(tweak: x => { x.Name = "Changed"; x.DriverUserId = 99; })).Success);

        _warehouses.ExistsByNameAsync("Taken", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Patch(tweak: x => x.Name = "Taken")).Success);

        Assert.Equal(("Old", WarehouseType.HeadOffice, null, null), (_existing.Name, _existing.Type, _existing.RestaurantId, _existing.DriverUserId));
        await _warehouses.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Patching_with_the_same_name_in_another_case_is_not_a_duplicate()
    {
        _warehouses.ExistsByNameAsync("OLD", 1, Arg.Any<CancellationToken>()).Returns(true);

        Assert.True((await Patch(tweak: x => x.Name = "OLD")).Success);
        Assert.Equal("OLD", _existing.Name);
    }
}
