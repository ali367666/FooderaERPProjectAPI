using Application.Common.Interfaces;
using Application.Warehouse.Queries.GetAll;
using Application.Warehouse.Queries.GetByCompanyId;
using Application.Warehouse.Queries.GetByDriverUserId;
using Application.Warehouse.Queries.GetById;
using Application.Warehouse.Queries.GetByRestaurantId;
using Application.Warehouse.Queries.GetWarehouseCards;
using Application.Warehouse.Queries.Search;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>
/// The warehouse lists and the single warehouse: the real repository on InMemory and the real mapping, so the tests pin who sees which
/// company's warehouses and what the response carries (branch name, responsible person, driver).
/// </summary>
public class WarehouseListQueryTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMapper _mapper = new MapperConfiguration(
        c => c.AddMaps(typeof(GetAllWarehousesQueryHandler).Assembly), NullLoggerFactory.Instance).CreateMapper();
    private readonly WarehouseRepository _repo;

    public WarehouseListQueryTests()
    {
        _repo = new WarehouseRepository(_db);
        _user.CompanyId.Returns(1);
        _user.IsSuperAdmin.Returns(false);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 2, Name = "Başqa" });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva" });
        _db.Warehouses.Add(new Warehouse { Id = 1, CompanyId = 1, Name = "Mətbəx anbarı", Type = WarehouseType.Restaurant, RestaurantId = 1, ResponsibleEmployeeId = 1, Address = "Bakı" });
        _db.Warehouses.Add(new Warehouse { Id = 2, CompanyId = 1, Name = "Baş anbar", Type = WarehouseType.HeadOffice, IsActive = false });
        _db.Warehouses.Add(new Warehouse { Id = 3, CompanyId = 1, Name = "Maşın", Type = WarehouseType.Vehicle, DriverUserId = 7 });
        _db.Warehouses.Add(new Warehouse { Id = 4, CompanyId = 2, Name = "Başqa anbar", Type = WarehouseType.Restaurant, RestaurantId = 2, DriverUserId = 7 });
        _db.SaveChanges();
    }

    private static int[] Ids<T>(Application.Common.Responce.BaseResponse<List<T>> r, Func<T, int> id) => r.Data!.Select(id).OrderBy(x => x).ToArray();

    // ---- all ----

    [Fact]
    public async Task A_company_admin_lists_only_their_own_warehouses_newest_first_whatever_company_is_asked()
    {
        var handler = new GetAllWarehousesQueryHandler(_repo, _user, _mapper, NullLogger<GetAllWarehousesQueryHandler>.Instance);

        var result = await handler.Handle(new GetAllWarehousesQuery(2), default);

        Assert.Equal(new[] { 3, 2, 1 }, result.Data!.Select(w => w.Id).ToArray());
    }

    [Fact]
    public async Task The_super_admin_lists_one_company_when_named_and_every_company_otherwise()
    {
        _user.IsSuperAdmin.Returns(true);
        var handler = new GetAllWarehousesQueryHandler(_repo, _user, _mapper, NullLogger<GetAllWarehousesQueryHandler>.Instance);

        Assert.Equal(new[] { 4 }, (await handler.Handle(new GetAllWarehousesQuery(2), default)).Data!.Select(w => w.Id).ToArray());
        Assert.Equal(4, (await handler.Handle(new GetAllWarehousesQuery(null), default)).Data!.Count);
        Assert.Equal(4, (await handler.Handle(new GetAllWarehousesQuery(0), default)).Data!.Count);
    }

    [Fact]
    public async Task The_response_carries_the_branch_the_responsible_person_and_the_flags()
    {
        var handler = new GetAllWarehousesQueryHandler(_repo, _user, _mapper, NullLogger<GetAllWarehousesQueryHandler>.Instance);

        var kitchen = (await handler.Handle(new GetAllWarehousesQuery(null), default)).Data!.Single(w => w.Id == 1);
        var head = (await handler.Handle(new GetAllWarehousesQuery(null), default)).Data!.Single(w => w.Id == 2);

        Assert.Equal(("Mərkəz", "Aygün Əliyeva", "Bakı", true), (kitchen.RestaurantName, kitchen.ResponsibleEmployeeFullName, kitchen.Address, kitchen.IsActive));
        Assert.False(head.IsActive);
        Assert.Null(head.RestaurantName);
    }

    // ---- by id ----

    [Fact]
    public async Task One_warehouse_is_found_by_id_and_another_companys_looks_like_it_does_not_exist()
    {
        var handler = new GetWarehouseByIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehouseByIdQueryHandler>.Instance);

        var own = await handler.Handle(new GetWarehouseByIdQuery(1), default);
        var foreign = await handler.Handle(new GetWarehouseByIdQuery(4), default);
        var missing = await handler.Handle(new GetWarehouseByIdQuery(99), default);

        Assert.True(own.Success);
        Assert.Equal("Mətbəx anbarı", own.Data!.Name);
        Assert.False(foreign.Success);
        Assert.Null(foreign.Data);
        Assert.Equal(missing.Message, foreign.Message);       // no hint that it exists elsewhere
    }

    [Fact]
    public async Task The_super_admin_opens_any_companys_warehouse()
    {
        _user.IsSuperAdmin.Returns(true);

        var result = await new GetWarehouseByIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehouseByIdQueryHandler>.Instance)
            .Handle(new GetWarehouseByIdQuery(4), default);

        Assert.True(result.Success);
        Assert.Equal(2, result.Data!.CompanyId);
    }

    // ---- by company ----

    [Fact]
    public async Task By_company_a_company_admin_always_gets_their_own_company_not_the_one_in_the_route()
    {
        var handler = new GetWarehousesByCompanyIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehousesByCompanyIdQueryHandler>.Instance);

        var result = await handler.Handle(new GetWarehousesByCompanyIdQuery(2), default);

        Assert.Equal(new[] { 1, 2, 3 }, Ids(result, w => w.Id));
    }

    [Fact]
    public async Task By_company_the_super_admin_gets_the_company_they_asked_for()
    {
        _user.IsSuperAdmin.Returns(true);

        var result = await new GetWarehousesByCompanyIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehousesByCompanyIdQueryHandler>.Instance)
            .Handle(new GetWarehousesByCompanyIdQuery(2), default);

        Assert.Equal(new[] { 4 }, Ids(result, w => w.Id));
    }

    [Fact]
    public void The_company_id_in_the_route_must_be_positive()
    {
        var validator = new GetWarehousesByCompanyIdQueryValidator();

        Assert.False(validator.Validate(new GetWarehousesByCompanyIdQuery(0)).IsValid);
        Assert.True(validator.Validate(new GetWarehousesByCompanyIdQuery(1)).IsValid);
    }

    // ---- by branch ----

    [Fact]
    public async Task By_branch_a_company_admin_gets_nothing_from_another_companys_branch()
    {
        var handler = new GetWarehousesByRestaurantIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehousesByRestaurantIdQueryHandler>.Instance);

        Assert.Equal(new[] { 1 }, Ids(await handler.Handle(new GetWarehousesByRestaurantIdQuery(1), default), w => w.Id));
        Assert.Empty((await handler.Handle(new GetWarehousesByRestaurantIdQuery(2), default)).Data!);
    }

    [Fact]
    public async Task By_branch_the_super_admin_sees_any_branch()
    {
        _user.IsSuperAdmin.Returns(true);

        var result = await new GetWarehousesByRestaurantIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehousesByRestaurantIdQueryHandler>.Instance)
            .Handle(new GetWarehousesByRestaurantIdQuery(2), default);

        Assert.Equal(new[] { 4 }, Ids(result, w => w.Id));
    }

    // ---- by driver ----

    [Fact]
    public async Task By_driver_a_company_admin_sees_only_the_drivers_vehicles_of_their_company()
    {
        var handler = new GetWarehousesByDriverUserIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehousesByDriverUserIdQueryHandler>.Instance);

        var result = await handler.Handle(new GetWarehousesByDriverUserIdQuery(7), default);

        Assert.Equal(new[] { 3 }, Ids(result, w => w.Id));
        Assert.Empty((await handler.Handle(new GetWarehousesByDriverUserIdQuery(99), default)).Data!);
    }

    [Fact]
    public async Task By_driver_the_super_admin_sees_the_drivers_warehouses_in_every_company()
    {
        _user.IsSuperAdmin.Returns(true);

        var result = await new GetWarehousesByDriverUserIdQueryHandler(_repo, _user, _mapper, NullLogger<GetWarehousesByDriverUserIdQueryHandler>.Instance)
            .Handle(new GetWarehousesByDriverUserIdQuery(7), default);

        Assert.Equal(new[] { 3, 4 }, Ids(result, w => w.Id));
    }

    // ---- search ----

    [Theory]
    [InlineData("mətbəx", new[] { 1 })]
    [InlineData("  ANBAR ", new[] { 1, 2 })]      // trimmed, any case
    [InlineData("3", new[] { 3 })]                 // by id
    [InlineData("yoxdur", new int[0])]
    [InlineData(null, new[] { 1, 2, 3 })]
    [InlineData("  ", new[] { 1, 2, 3 })]
    public async Task The_search_matches_the_name_or_the_id_inside_the_company(string? search, int[] expected)
    {
        var handler = new SearchWarehousesQueryHandler(_repo, _user, _mapper, NullLogger<SearchWarehousesQueryHandler>.Instance);

        var result = await handler.Handle(new SearchWarehousesQuery(1, search), default);

        Assert.Equal(expected, Ids(result, w => w.Id));
    }

    [Fact]
    public async Task The_search_of_a_company_admin_stays_in_their_company_and_the_super_admin_picks_the_company()
    {
        var handler = new SearchWarehousesQueryHandler(_repo, _user, _mapper, NullLogger<SearchWarehousesQueryHandler>.Instance);

        Assert.Empty((await handler.Handle(new SearchWarehousesQuery(2, "Başqa"), default)).Data!);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(new[] { 4 }, Ids(await handler.Handle(new SearchWarehousesQuery(2, "Başqa"), default), w => w.Id));
    }

    // ---- cards ----

    [Fact]
    public async Task The_cards_count_the_companys_warehouses_and_the_active_ones()
    {
        var cards = await new GetWarehouseCardsQueryHandler(_repo, _user).Handle(new GetWarehouseCardsQuery(), default);

        Assert.Equal((3, 2), (cards.Total, cards.Active));      // company 2's warehouse is not counted
    }
}
