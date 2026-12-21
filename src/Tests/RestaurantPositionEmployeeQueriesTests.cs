using Application.Abstractions.Repositories;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Restaurant.Dtos.Responce;
using Application.Employees.Dtos;
using Application.Employees.Dtos.Response;
using Application.Employees.Queries.GetAll;
using Application.Employees.Queries.GetById;
using Application.Employees.Queries.GetEmployeeCards;
using Application.Employees.Queries.GetEmployeesByPosition;
using Application.Position.Dtos;
using Application.Positions.Commands.Delete;
using Application.Positions.Commands.Update;
using Application.Positions.Queries.GetAll;
using Application.Positions.Queries.GetById;
using Application.Restaurant.Dtos.Response;
using Application.Restaurant.Queries;
using Application.Restaurant.Queries.GetBranchCards;
using Application.RestaurantSettings.Commands.SetModules;
using Application.RestaurantSettings.Queries;
using Application.RestaurantSection.Queries;
using Application.RestaurantTables.Dtos.Response;
using Application.RestaurantTables.Queries.GetAll;
using Application.RestaurantTables.Queries.GetById;
using Application.RestaurantTables.Queries.GetTableCards;
using Application.EmployeeLeaves.Dtos.Response;
using Application.EmployeeLeaves.Queries.GetEmployeeLeaves;
using AutoMapper;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Pos = Domain.Entities.Position;
using Rest = Domain.Entities.Restaurant;
using Table = Domain.Entities.RestaurantTable;

namespace Tests;

public class RestaurantPositionEmployeeQueriesTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IPositionRepository _positions = Substitute.For<IPositionRepository>();
    private readonly IEmployeeRepository _employees = Substitute.For<IEmployeeRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICompanySettingsRepository _companySettings = Substitute.For<ICompanySettingsRepository>();
    private readonly IRestaurantSettingsRepository _restaurantSettings = Substitute.For<IRestaurantSettingsRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    public RestaurantPositionEmployeeQueriesTests()
    {
        _user.CompanyId.Returns(1);
        _mapper.Map<List<RestaurantResponse>>(Arg.Any<object>()).Returns(c =>
            ((List<Rest>)c[0]).Select(r => new RestaurantResponse { Id = r.Id, Name = r.Name, CompanyId = r.CompanyId }).ToList());
        _mapper.Map<RestaurantResponse>(Arg.Any<object>()).Returns(c =>
        {
            var r = (Rest)c[0];
            return new RestaurantResponse { Id = r.Id, Name = r.Name, CompanyId = r.CompanyId };
        });
    }

    // ---- restaurants ----

    private static Rest Branch(int id, int companyId = 1) => new() { Id = id, CompanyId = companyId, Name = $"Branch{id}" };

    private GetAllRestaurantsQueryHandler AllRestaurants() => new(_restaurants, _user, _mapper, NullLogger<GetAllRestaurantsQueryHandler>.Instance);

    [Fact]
    public async Task Branches_are_scoped_to_the_callers_company_and_carry_their_module_and_menu_view_counts()
    {
        _restaurants.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Rest> { Branch(1), Branch(2) });
        _restaurants.GetBranchFiguresAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, (int Modules, int Views)> { [1] = (3, 12) });

        var r = await AllRestaurants().Handle(new GetAllRestaurantsQuery(CompanyId: 9), default);   // another company is ignored

        Assert.Equal(new[] { 1, 2 }, r.Data!.Select(x => x.Id));
        Assert.Equal((3, 12), (r.Data![0].ModuleCount, r.Data![0].MenuViewCount));
        Assert.Equal((0, 0), (r.Data![1].ModuleCount, r.Data![1].MenuViewCount));
        await _restaurants.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_sees_one_chosen_company_or_every_company()
    {
        _user.IsSuperAdmin.Returns(true);
        _restaurants.GetByCompanyIdAsync(9, Arg.Any<CancellationToken>()).Returns(new List<Rest> { Branch(5, 9) });
        _restaurants.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Rest> { Branch(1), Branch(5, 9) });
        _restaurants.GetBranchFiguresAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, (int Modules, int Views)>());

        Assert.Single((await AllRestaurants().Handle(new GetAllRestaurantsQuery(9), default)).Data!);
        Assert.Equal(2, (await AllRestaurants().Handle(new GetAllRestaurantsQuery(), default)).Data!.Count);
        Assert.Equal(2, (await AllRestaurants().Handle(new GetAllRestaurantsQuery(0), default)).Data!.Count);
    }

    [Fact]
    public async Task One_branch_is_hidden_from_other_companies_unless_super_admin()
    {
        _restaurants.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Branch(1));
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Branch(2, 2));
        var h = new GetRestaurantByIdQueryHandler(_restaurants, _user, _mapper, NullLogger<GetRestaurantByIdQueryHandler>.Instance);

        Assert.True((await h.Handle(new GetRestaurantByIdQuery(1), default)).Success);
        Assert.False((await h.Handle(new GetRestaurantByIdQuery(2), default)).Success);
        Assert.False((await h.Handle(new GetRestaurantByIdQuery(99), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await h.Handle(new GetRestaurantByIdQuery(2), default)).Success);
    }

    [Fact]
    public async Task Branches_by_company_ignore_the_requested_company_for_a_tenant_user()
    {
        _restaurants.GetByCompanyIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(c => new List<Rest> { Branch(1, c.Arg<int>()) });
        var h = new GetRestaurantsByCompanyIdQueryHandler(_restaurants, _user, _mapper, NullLogger<GetRestaurantsByCompanyIdQueryHandler>.Instance);

        Assert.Equal(1, (await h.Handle(new GetRestaurantsByCompanyIdQuery(7), default)).Data!.Single().CompanyId);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(7, (await h.Handle(new GetRestaurantsByCompanyIdQuery(7), default)).Data!.Single().CompanyId);
    }

    [Fact]
    public async Task Branch_and_table_cards_are_counted_for_the_callers_company()
    {
        var branchCards = new BranchCards(3, 2, 1, 1);
        _restaurants.GetCardsAsync(1, Arg.Any<CancellationToken>()).Returns(branchCards);
        Assert.Equal(branchCards, await new GetBranchCardsQueryHandler(_restaurants, _user).Handle(new GetBranchCardsQuery(), default));

        var tables = Substitute.For<IRestaurantTableRepository>();
        var cards = new TableCards(10, 4, 6, 40, 120m, 8m);
        tables.GetCardsAsync(1, 5, RestaurantTableType.Kabinet, Arg.Any<CancellationToken>()).Returns(cards);
        Assert.Equal(cards, await new GetTableCardsQueryHandler(tables, _user).Handle(new GetTableCardsQuery(5, RestaurantTableType.Kabinet), default));
    }

    // ---- branch modules ----

    private SetRestaurantModulesCommandHandler SetModules() => new(_restaurants, _companySettings, _restaurantSettings, _user);

    [Fact]
    public async Task Branch_modules_can_only_be_set_for_a_branch_of_a_company_in_kompleks_mode()
    {
        _restaurants.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Branch(1));
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Branch(2, 2));
        var req = new SetRestaurantModulesRequest { ModuleAnbar = true };

        Assert.False((await SetModules().Handle(new SetRestaurantModulesCommand(99, req), default)).Success);   // missing
        Assert.False((await SetModules().Handle(new SetRestaurantModulesCommand(2, req), default)).Success);    // another company

        _companySettings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { ModuleKompleks = false });
        Assert.False((await SetModules().Handle(new SetRestaurantModulesCommand(1, req), default)).Success);    // not a kompleks
        await _restaurantSettings.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Setting_branch_modules_creates_the_settings_row_once_and_copies_every_flag()
    {
        _restaurants.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Branch(1));
        _companySettings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { ModuleKompleks = true });
        RestaurantSettings? created = null;
        await _restaurantSettings.AddAsync(Arg.Do<RestaurantSettings>(s => created = s), Arg.Any<CancellationToken>());
        var req = new SetRestaurantModulesRequest
        {
            ModuleAnbar = true, ModuleRezervasyon = true, ModuleMasaBolge = true, ModulePaket = true,
            ModuleOtel = false, ModuleFitnes = true, ModuleDataSecimi = false, ModuleQiymetSor = true,
        };

        var r = await SetModules().Handle(new SetRestaurantModulesCommand(1, req), default);

        Assert.True(r.Success);
        Assert.NotNull(created);
        Assert.Equal((true, true, true, true, false, true, false, true),
            (created!.ModuleAnbar, created.ModuleRezervasyon, created.ModuleMasaBolge, created.ModulePaket, created.ModuleOtel, created.ModuleFitnes, created.ModuleDataSecimi, created.ModuleQiymetSor));
        await _restaurantSettings.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // an existing row is updated, not added again
        var existing = new RestaurantSettings { RestaurantId = 1, ModuleAnbar = true };
        _restaurantSettings.GetByRestaurantIdAsync(1, Arg.Any<CancellationToken>()).Returns(existing);
        await SetModules().Handle(new SetRestaurantModulesCommand(1, new SetRestaurantModulesRequest()), default);
        Assert.False(existing.ModuleAnbar);
        await _restaurantSettings.Received(1).AddAsync(Arg.Any<RestaurantSettings>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reading_branch_modules_gives_the_defaults_when_nothing_was_saved()
    {
        _restaurants.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Branch(1));
        var h = new GetRestaurantModulesQueryHandler(_restaurantSettings, _restaurants, _user);

        var none = await h.Handle(new GetRestaurantModulesQuery(1), default);
        Assert.True(none.Success);
        Assert.NotNull(none.Data);

        _restaurantSettings.GetByRestaurantIdAsync(1, Arg.Any<CancellationToken>())
            .Returns(new RestaurantSettings { RestaurantId = 1, ModulePaket = true, ModuleQiymetSor = true });
        var saved = await h.Handle(new GetRestaurantModulesQuery(1), default);
        Assert.True(saved.Data!.ModulePaket);
        Assert.True(saved.Data.ModuleQiymetSor);
        Assert.False(saved.Data.ModuleOtel);
    }

    // ---- sections and tables ----

    [Fact]
    public async Task Sections_of_a_branch_are_listed_for_the_callers_company()
    {
        var sections = Substitute.For<IRestaurantSectionRepository>();
        sections.GetAllByRestaurantAsync(1, 4, Arg.Any<CancellationToken>())
            .Returns(new List<Domain.Entities.RestaurantSection> { new() { Id = 1, RestaurantId = 4, Name = "Terrace", IsActive = true, IsBanquet = true } });

        var branches = Substitute.For<IRestaurantRepository>();
        branches.GetByIdAsync(4, Arg.Any<CancellationToken>()).Returns(new Domain.Entities.Restaurant { Id = 4, CompanyId = 1 });

        var r = await new GetAllRestaurantSectionsQueryHandler(sections, branches, _user).Handle(new GetAllRestaurantSectionsQuery(4), default);

        Assert.Equal(("Terrace", true, true), (r.Single().Name, r.Single().IsActive, r.Single().IsBanquet));
    }

    [Fact]
    public async Task The_superadmin_without_a_company_sees_the_sections_of_the_branch_by_its_company()
    {
        var sections = Substitute.For<IRestaurantSectionRepository>();
        sections.GetAllByRestaurantAsync(7, 4, Arg.Any<CancellationToken>())
            .Returns(new List<Domain.Entities.RestaurantSection> { new() { Id = 1, RestaurantId = 4, Name = "Terrace" } });
        var branches = Substitute.For<IRestaurantRepository>();
        branches.GetByIdAsync(4, Arg.Any<CancellationToken>()).Returns(new Domain.Entities.Restaurant { Id = 4, CompanyId = 7 });
        var admin = Substitute.For<ICurrentUserService>();
        admin.IsSuperAdmin.Returns(true);
        admin.CompanyId.Returns(0);

        var r = await new GetAllRestaurantSectionsQueryHandler(sections, branches, admin).Handle(new GetAllRestaurantSectionsQuery(4), default);

        Assert.Equal("Terrace", Assert.Single(r).Name);
    }

    [Fact]
    public async Task Sections_of_a_branch_of_another_company_are_not_listed()
    {
        var sections = Substitute.For<IRestaurantSectionRepository>();
        var branches = Substitute.For<IRestaurantRepository>();
        branches.GetByIdAsync(4, Arg.Any<CancellationToken>()).Returns(new Domain.Entities.Restaurant { Id = 4, CompanyId = 9 });

        var r = await new GetAllRestaurantSectionsQueryHandler(sections, branches, _user).Handle(new GetAllRestaurantSectionsQuery(4), default);

        Assert.Empty(r);
    }

    [Fact]
    public async Task Tables_are_listed_and_fetched_within_the_callers_company_and_a_missing_one_is_refused()
    {
        var tables = Substitute.For<IRestaurantTableRepository>();
        var t = new Table { Id = 3, RestaurantId = 4, Name = "T3", Capacity = 6, HourlyRate = 12m, Restaurant = Branch(4) };
        tables.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Table> { t, new() { Id = 4, RestaurantId = 4, Name = "T4" } });
        tables.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(t);

        var orders = Substitute.For<IOrderRepository>();
        orders.GetTableIdsWithOpenOrderAsync(Arg.Any<IReadOnlyCollection<int>>(), 1, Arg.Any<CancellationToken>())
            .Returns(new HashSet<int> { 3 });

        var all = await new GetAllRestaurantTablesQueryHandler(tables, _user, orders).Handle(new GetAllRestaurantTablesQuery(), default);
        Assert.Equal(2, all.Count);
        Assert.Equal(("Branch4", 6, 12m), (all[0].RestaurantName, all[0].Capacity, all[0].HourlyRate));
        Assert.Equal(string.Empty, all[1].RestaurantName);       // no branch loaded
        Assert.Equal(new[] { true, false }, all.Select(x => x.IsOccupied));   // taken = has an open bill

        var one = await new GetRestaurantTableByIdQueryHandler(tables, _user, orders).Handle(new GetRestaurantTableByIdQuery { Id = 3 }, default);
        Assert.Equal("T3", one.Name);
        Assert.True(one.IsOccupied);
        await Assert.ThrowsAnyAsync<Exception>(() => new GetRestaurantTableByIdQueryHandler(tables, _user, orders).Handle(new GetRestaurantTableByIdQuery { Id = 99 }, default));
    }

    // ---- positions ----

    private static Pos Position(int id, int companyId = 1, int dept = 5, string name = "Waiter") =>
        new() { Id = id, CompanyId = companyId, DepartmentId = dept, Name = name, Department = new Department { Id = dept, Name = "Hall" } };

    [Fact]
    public async Task Positions_are_listed_for_the_callers_company_and_a_super_admin_must_name_a_valid_one()
    {
        _positions.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Pos> { Position(1) });
        var h = new GetAllPositionsQueryHandler(_positions, _user);

        var own = await h.Handle(new GetAllPositionsQuery(9), default);       // requested company ignored
        Assert.Equal("Hall", own.Data!.Single().DepartmentName);

        _user.IsSuperAdmin.Returns(true);
        Assert.False((await h.Handle(new GetAllPositionsQuery(0), default)).Success);
        _user.CompanyId.Returns(0);
        _user.IsSuperAdmin.Returns(false);
        Assert.False((await h.Handle(new GetAllPositionsQuery(1), default)).Success);   // no company context at all
    }

    [Fact]
    public async Task One_position_is_returned_only_inside_the_callers_company()
    {
        _positions.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Position(1));
        _positions.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Position(2, companyId: 2));
        var h = new GetPositionByIdQueryHandler(_positions, _user);

        Assert.Equal("Waiter", (await h.Handle(new GetPositionByIdQuery(1), default)).Data!.Name);
        Assert.False((await h.Handle(new GetPositionByIdQuery(2), default)).Success);
        Assert.False((await h.Handle(new GetPositionByIdQuery(99), default)).Success);

        _user.CompanyId.Returns(0);
        Assert.False((await h.Handle(new GetPositionByIdQuery(1), default)).Success);
    }

    private DeletePositionCommandHandler DeletePos() => new(_positions, _user, _audit, NullLogger<DeletePositionCommandHandler>.Instance);

    [Fact]
    public async Task A_position_with_employees_cannot_be_deleted_and_a_free_one_is_removed_and_audited()
    {
        _positions.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(Position(1));
        _positions.GetByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(Position(2));
        _positions.HasAnyEmployeeAsync(1, Arg.Any<CancellationToken>()).Returns(true);

        Assert.False((await DeletePos().Handle(new DeletePositionCommand(1), default)).Success);
        Assert.False((await DeletePos().Handle(new DeletePositionCommand(99), default)).Success);
        _positions.DidNotReceiveWithAnyArgs().Delete(default!);

        Assert.True((await DeletePos().Handle(new DeletePositionCommand(2), default)).Success);
        _positions.Received(1).Delete(Arg.Is<Pos>(p => p.Id == 2));
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.EntityName == "Position" && e.ActionType == "Delete"), Arg.Any<CancellationToken>());

        _user.CompanyId.Returns(0);
        Assert.False((await DeletePos().Handle(new DeletePositionCommand(2), default)).Success);
    }

    private UpdatePositionCommandHandler UpdatePos()
    {
        var resolver = new DepartmentResolver(_companySettings, Substitute.For<IDepartmentRepository>(), _positions);
        return new(_positions, _user, _audit, NullLogger<UpdatePositionCommandHandler>.Instance, resolver);
    }

    [Fact]
    public async Task Updating_a_position_renames_it_inside_its_department_and_refuses_duplicates_and_foreign_departments()
    {
        var p = Position(1, name: "Waiter");
        _positions.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(p);
        _positions.DepartmentExistsAsync(5, 1, Arg.Any<CancellationToken>()).Returns(true);
        _positions.ExistsByNameAsync(1, 5, "Chef", Arg.Any<CancellationToken>()).Returns(true);

        // duplicate name in the same department
        Assert.False((await UpdatePos().Handle(new UpdatePositionCommand(1, new UpdatePositionRequest { DepartmentId = 5, Name = "Chef" }), default)).Success);
        // department of another company
        Assert.False((await UpdatePos().Handle(new UpdatePositionCommand(1, new UpdatePositionRequest { DepartmentId = 8, Name = "Host" }), default)).Success);
        // missing position
        Assert.False((await UpdatePos().Handle(new UpdatePositionCommand(99, new UpdatePositionRequest { DepartmentId = 5, Name = "Host" }), default)).Success);
        Assert.Equal("Waiter", p.Name);

        // a case-only rename of itself is not a duplicate
        _positions.ExistsByNameAsync(1, 5, "WAITER", Arg.Any<CancellationToken>()).Returns(true);
        Assert.True((await UpdatePos().Handle(new UpdatePositionCommand(1, new UpdatePositionRequest { DepartmentId = 5, Name = "  WAITER " }), default)).Success);
        Assert.Equal("WAITER", p.Name);

        var ok = await UpdatePos().Handle(new UpdatePositionCommand(1, new UpdatePositionRequest { DepartmentId = 5, Name = "Host", Description = "front" }), default);
        Assert.True(ok.Success);
        Assert.Equal(("Host", "front"), (p.Name, p.Description));
        await _audit.Received().LogAsync(Arg.Is<AuditLogEntry>(e => e.EntityName == "Position" && e.ActionType == "Update"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_may_move_a_position_to_another_company_and_a_tenant_may_not()
    {
        var p = Position(1, companyId: 2);
        _positions.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(p);
        _positions.DepartmentExistsAsync(7, 3, Arg.Any<CancellationToken>()).Returns(true);
        _user.IsSuperAdmin.Returns(true);

        var r = await UpdatePos().Handle(new UpdatePositionCommand(1, new UpdatePositionRequest { DepartmentId = 7, Name = "Host", CompanyId = 3 }), default);

        Assert.True(r.Success);
        Assert.Equal((3, 7), (p.CompanyId, p.DepartmentId));

        _user.IsSuperAdmin.Returns(false);
        _user.CompanyId.Returns(0);
        Assert.False((await UpdatePos().Handle(new UpdatePositionCommand(1, new UpdatePositionRequest { DepartmentId = 7, Name = "Host" }), default)).Success);
    }

    // ---- employees ----

    private static Employee Staff(int id, bool active = true, string first = "Ali", string last = "Aliyev") => new()
    {
        Id = id, CompanyId = 1, FirstName = first, LastName = last, IsActive = active, PositionId = 5, DepartmentId = 5, RestaurantId = 4,
        PhoneNumber = "050", Email = "a@b.c", Position = new Pos { Id = 5, Name = "Waiter", RoleId = 3 },
        Department = new Department { Id = 5, Name = "Hall" }, Restaurant = Branch(4),
    };

    private GetAllEmployeesQueryHandler AllEmployees() => new(_employees, _user);

    [Fact]
    public async Task Without_the_view_permission_only_active_employees_are_listed_and_without_private_details()
    {
        _employees.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Employee> { Staff(1), Staff(2, active: false) });
        _user.HasPermission(AppPermissions.EmployeeView).Returns(false);

        var r = await AllEmployees().Handle(new GetAllEmployeesQuery(9), default);

        var only = r.Data!.Single();
        Assert.Equal("Ali Aliyev", only.FullName);
        Assert.Equal(3, only.RoleId);
        Assert.Null(only.PhoneNumber);
        Assert.Null(only.Email);
        await _employees.DidNotReceiveWithAnyArgs().GetPhotosAsync(default!, default);
    }

    [Fact]
    public async Task With_the_view_permission_everyone_is_listed_with_details_photo_and_leave_flag()
    {
        _employees.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Employee> { Staff(1), Staff(2, active: false) });
        _user.HasPermission(AppPermissions.EmployeeView).Returns(true);
        _employees.GetPhotosAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, string?> { [1] = "/p/1.png" });
        _employees.GetIdsOnLeaveAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 2 });

        var r = await AllEmployees().Handle(new GetAllEmployeesQuery(9), default);

        Assert.Equal(2, r.Data!.Count);
        var one = r.Data.Single(x => x.Id == 1);
        Assert.Equal(("050", "Hall", "Branch4", "/p/1.png", false), (one.PhoneNumber, one.DepartmentName, one.RestaurantName, one.PhotoUrl, one.IsOnLeave));
        Assert.True(r.Data.Single(x => x.Id == 2).IsOnLeave);
    }

    [Fact]
    public async Task A_super_admin_lists_the_chosen_company_and_falls_back_to_their_own_without_one()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.HasPermission(AppPermissions.EmployeeView).Returns(false);
        _employees.GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<Employee>());

        await AllEmployees().Handle(new GetAllEmployeesQuery(9), default);
        await AllEmployees().Handle(new GetAllEmployeesQuery(0), default);

        await _employees.Received(1).GetAllAsync(9, Arg.Any<CancellationToken>());
        await _employees.Received(1).GetAllAsync(1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task One_employee_is_looked_up_inside_the_callers_company_and_a_super_admin_looks_anywhere()
    {
        _employees.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(Staff(1));
        _employees.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Staff(2));
        var h = new GetEmployeeByIdQueryHandler(_employees, _user);

        var found = await h.Handle(new GetEmployeeByIdQuery(1), default);
        Assert.Equal(("Ali Aliyev", "Waiter"), (found.Data!.FullName, found.Data.PositionName));
        Assert.False((await h.Handle(new GetEmployeeByIdQuery(2), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await h.Handle(new GetEmployeeByIdQuery(2), default)).Success);
    }

    [Fact]
    public async Task Employees_by_position_need_a_company_and_a_position_to_search_by()
    {
        _employees.GetByPositionAsync(1, 5, null, Arg.Any<CancellationToken>()).Returns(new List<Employee> { Staff(1) });
        var h = new GetEmployeesByPositionQueryHandler(_employees, _user);

        Assert.Single((await h.Handle(new GetEmployeesByPositionQuery(5, null, 9), default)).Data!);          // tenant: company 9 ignored
        Assert.Empty((await h.Handle(new GetEmployeesByPositionQuery(null, "  ", null), default)).Data!);       // nothing to search by
        Assert.Empty((await h.Handle(new GetEmployeesByPositionQuery(0, null, null), default)).Data!);
        await _employees.DidNotReceive().GetByPositionAsync(1, null, Arg.Any<string?>(), Arg.Any<CancellationToken>());

        _user.IsSuperAdmin.Returns(true);
        Assert.Empty((await h.Handle(new GetEmployeesByPositionQuery(5, null, null), default)).Data!);          // super admin must name a company
        Assert.Empty((await h.Handle(new GetEmployeesByPositionQuery(5, null, 0), default)).Data!);
    }

    [Fact]
    public async Task Employee_cards_and_leaves_are_read_for_the_callers_company()
    {
        var cards = new EmployeeCards(10, 8, 1, 2);
        _employees.GetCardsAsync(1, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(cards);
        Assert.Equal(cards, await new GetEmployeeCardsQueryHandler(_employees, _user).Handle(new GetEmployeeCardsQuery(), default));

        var leaves = Substitute.For<IEmployeeLeaveRepository>();
        leaves.GetAllAsync(1, 7, Arg.Any<CancellationToken>()).Returns(new List<EmployeeLeave> { new() { Id = 1, EmployeeId = 7 } });
        _mapper.Map<List<EmployeeLeaveResponse>>(Arg.Any<object>()).Returns(c => ((List<EmployeeLeave>)c[0]).Select(x => new EmployeeLeaveResponse(x.Id, x.EmployeeId, "Ali", DateTime.UtcNow, DateTime.UtcNow, null)).ToList());

        var r = await new GetEmployeeLeavesQueryHandler(leaves, _mapper, _user).Handle(new GetEmployeeLeavesQuery(7), default);

        Assert.Equal(1, r.Single().Id);
    }
}
