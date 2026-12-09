using System.Linq.Expressions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Warehouse.Commands.Create;
using Application.Warehouse.Commands.Delete;
using Application.Warehouse.Dtos.Request;
using Application.Warehouse.Dtos.Response;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class WarehouseTests
{
    private readonly IWarehouseRepository _warehouses = Substitute.For<IWarehouseRepository>();
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IEmployeeRepository _employees = Substitute.For<IEmployeeRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    public WarehouseTests()
    {
        _user.CompanyId.Returns(1);
        _companies.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        _restaurants.ExistsAsync(Arg.Any<Expression<Func<Restaurant, bool>>>(), Arg.Any<CancellationToken>()).Returns(true);
        _mapper.Map<WarehouseResponse>(Arg.Any<object>()).Returns(new WarehouseResponse());
    }

    private Task<Application.Common.Responce.BaseResponse<WarehouseResponse>> Create(Action<CreateWarehouseRequest>? tweak = null)
    {
        var r = new CreateWarehouseRequest { Name = " Main ", Type = WarehouseType.HeadOffice, Address = " Baku " };
        tweak?.Invoke(r);
        return new CreateWarehouseCommandHandler(_warehouses, _companies, _restaurants, _users, _employees, Substitute.For<IAuditLogService>(),
            _mapper, NullLogger<CreateWarehouseCommandHandler>.Instance, _user).Handle(new CreateWarehouseCommand(r), default);
    }

    [Fact]
    public async Task A_head_office_warehouse_is_created_active_under_the_callers_company()
    {
        var r = await Create();

        Assert.True(r.Success);
        await _warehouses.Received(1).AddAsync(
            Arg.Is<Warehouse>(w => w.CompanyId == 1 && w.Name == "Main" && w.Address == "Baku" && w.IsActive && w.RestaurantId == null && w.DriverUserId == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_tenant_admin_cannot_pick_another_company()
    {
        await Create(r => r.CompanyId = 2);
        await _warehouses.Received(1).AddAsync(Arg.Is<Warehouse>(w => w.CompanyId == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_restaurant_warehouse_keeps_its_branch_and_drops_the_driver()
    {
        await Create(r => { r.Type = WarehouseType.Restaurant; r.RestaurantId = 4; r.DriverUserId = 9; });
        await _warehouses.Received(1).AddAsync(Arg.Is<Warehouse>(w => w.RestaurantId == 4 && w.DriverUserId == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_restaurant_warehouse_needs_a_branch_of_the_company()
    {
        _restaurants.ExistsAsync(Arg.Any<Expression<Func<Restaurant, bool>>>(), Arg.Any<CancellationToken>()).Returns(false);
        var r = await Create(x => { x.Type = WarehouseType.Restaurant; x.RestaurantId = 4; });
        Assert.False(r.Success);
        await _warehouses.DidNotReceive().AddAsync(Arg.Any<Warehouse>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_vehicle_warehouse_needs_a_driver_of_the_same_company()
    {
        _users.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(new User { Id = 9, CompanyId = 2 });
        Assert.False((await Create(r => { r.Type = WarehouseType.Vehicle; r.DriverUserId = 9; })).Success);
        Assert.False((await Create(r => { r.Type = WarehouseType.Vehicle; r.DriverUserId = 99; })).Success);

        _users.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(new User { Id = 10, CompanyId = 1 });
        Assert.True((await Create(r => { r.Type = WarehouseType.Vehicle; r.DriverUserId = 10; })).Success);
        await _warehouses.Received(1).AddAsync(Arg.Is<Warehouse>(w => w.DriverUserId == 10), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_duplicate_name_or_unknown_company_is_refused()
    {
        _warehouses.ExistsByNameAsync("Main", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Create()).Success);

        _warehouses.ExistsByNameAsync("Main", 1, Arg.Any<CancellationToken>()).Returns(false);
        _companies.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(false);
        Assert.False((await Create()).Success);
        await _warehouses.DidNotReceive().AddAsync(Arg.Any<Warehouse>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_responsible_employee_must_belong_to_the_company()
    {
        Assert.False((await Create(r => r.ResponsibleEmployeeId = 5)).Success);

        _employees.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 5, CompanyId = 1 });
        Assert.True((await Create(r => r.ResponsibleEmployeeId = 5)).Success);
        await _warehouses.Received(1).AddAsync(Arg.Is<Warehouse>(w => w.ResponsibleEmployeeId == 5), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(WarehouseType.HeadOffice, 4, null, false)]
    [InlineData(WarehouseType.HeadOffice, null, 9, false)]
    [InlineData(WarehouseType.HeadOffice, null, null, true)]
    [InlineData(WarehouseType.Restaurant, null, null, false)]
    [InlineData(WarehouseType.Restaurant, 4, null, true)]
    [InlineData(WarehouseType.Restaurant, 4, 9, false)]
    [InlineData(WarehouseType.Vehicle, null, null, false)]
    [InlineData(WarehouseType.Vehicle, null, 9, true)]
    [InlineData(WarehouseType.Vehicle, 4, 9, false)]
    public void The_validator_matches_the_type_with_its_related_entity(WarehouseType type, int? restaurantId, int? driverId, bool valid)
    {
        var cmd = new CreateWarehouseCommand(new CreateWarehouseRequest { Name = "W", CompanyId = 1, Type = type, RestaurantId = restaurantId, DriverUserId = driverId });
        Assert.Equal(valid, new CreateWarehouseCommandValidator().Validate(cmd).IsValid);
    }

    [Fact]
    public void The_validator_needs_a_name_of_at_most_100_characters_and_a_company()
    {
        var v = new CreateWarehouseCommandValidator();
        CreateWarehouseCommand Cmd(string name, int company) => new(new CreateWarehouseRequest { Name = name, CompanyId = company, Type = WarehouseType.HeadOffice });
        Assert.False(v.Validate(Cmd("", 1)).IsValid);
        Assert.False(v.Validate(Cmd(new string('x', 101), 1)).IsValid);
        Assert.False(v.Validate(Cmd("W", 0)).IsValid);
        Assert.True(v.Validate(Cmd(new string('x', 100), 1)).IsValid);
    }

    private DeleteWarehouseCommandHandler Deleter()
        => new(_warehouses, _users, Substitute.For<IAuditLogService>(), NullLogger<DeleteWarehouseCommandHandler>.Instance, _user);

    [Fact]
    public async Task Deleting_a_warehouse_unlinks_its_users_first()
    {
        var w = new Warehouse { Id = 5, CompanyId = 1, Name = "W" };
        var u1 = new User { Id = 1, WarehouseId = 5 };
        var u2 = new User { Id = 2, WarehouseId = 5 };
        _warehouses.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(w);
        _users.GetAllByWarehouseIdAsync(5, Arg.Any<CancellationToken>()).Returns(new List<User> { u1, u2 });

        var r = await Deleter().Handle(new DeleteWarehouseCommand(5), default);

        Assert.True(r.Success);
        Assert.Null(u1.WarehouseId);
        Assert.Null(u2.WarehouseId);
        _warehouses.Received(1).Delete(w);
    }

    [Fact]
    public async Task A_missing_warehouse_or_one_of_another_company_is_not_deleted()
    {
        Assert.False((await Deleter().Handle(new DeleteWarehouseCommand(9), default)).Success);

        var foreign = new Warehouse { Id = 6, CompanyId = 2 };
        _warehouses.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(foreign);
        Assert.False((await Deleter().Handle(new DeleteWarehouseCommand(6), default)).Success);
        _warehouses.DidNotReceive().Delete(Arg.Any<Warehouse>());
    }
}
