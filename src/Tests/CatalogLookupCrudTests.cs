using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.MenuCategories.Commands.Update;
using Application.MenuCategories.Dtos;
using Application.MenuCategories.Queries.GetAll;
using Application.MenuCategories.Queries.GetById;
using Application.MenuItemType.Commands;
using Application.MenuItemType.Dtos;
using Application.MenuItemType.Queries;
using Application.PrinterStationType.Commands;
using Application.PrinterStationType.Dtos;
using Application.PrinterStationType.Queries;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Persistence.Repositories;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Menu categories, menu item types and printer stations: the small lookup lists. Real repositories on the InMemory database.</summary>
public class CatalogLookupCrudTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    public CatalogLookupCrudTests() => _user.CompanyId.Returns(1);

    // ---- menu categories ----

    private void Cat(int id, string name, int? parent = null, int company = 1)
    {
        _db.MenuCategories.Add(new MenuCategory { Id = id, CompanyId = company, Name = name, ParentCategoryId = parent });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private UpdateMenuCategoryCommandHandler UpdateCat() =>
        new(new MenuCategoryRepository(_db), _audit, NullLogger<UpdateMenuCategoryCommandHandler>.Instance, _user);

    private static UpdateMenuCategoryCommand UpdateCmd(int id, Action<UpdateMenuCategoryRequest>? tweak = null, int company = 0)
    {
        var r = new UpdateMenuCategoryRequest { Name = " İçkilər ", Description = " soyuq ", ImageUrl = " ", IsActive = true };
        tweak?.Invoke(r);
        return new UpdateMenuCategoryCommand(id, company, r);
    }

    [Fact]
    public async Task Updating_a_category_trims_its_texts_clears_blank_ones_saves_and_writes_an_audit_entry()
    {
        Cat(1, "Köhnə");

        await UpdateCat().Handle(UpdateCmd(1, r => { r.IsSetCategory = true; r.ExcludeFromDiscount = true; }), default);

        var c = _db.MenuCategories.AsNoTracking().Single();
        Assert.Equal(("İçkilər", "soyuq", null, true, true), (c.Name, c.Description, c.ImageUrl, c.IsSetCategory, c.ExcludeFromDiscount));
        await _audit.Received(1).LogAsync(Arg.Is<Application.Common.Models.AuditLogEntry>(e => e.EntityName == "MenuCategory" && e.ActionType == "Update" && e.EntityId == "1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_undo_the_category_update()
    {
        Cat(1, "Köhnə");
        _audit.LogAsync(default!, default).ReturnsForAnyArgs<Task>(_ => throw new InvalidOperationException("log down"));

        await UpdateCat().Handle(UpdateCmd(1), default);

        Assert.Equal("İçkilər", _db.MenuCategories.AsNoTracking().Single().Name);
    }

    [Fact]
    public async Task A_category_cannot_take_the_name_of_another_but_may_change_only_the_case_of_its_own()
    {
        Cat(1, "Teas");
        Cat(2, "Sweets");

        await Assert.ThrowsAsync<BadRequestException>(() => UpdateCat().Handle(UpdateCmd(2, r => r.Name = "teas"), default));
        await UpdateCat().Handle(UpdateCmd(2, r => r.Name = "SWEETS"), default);

        Assert.Equal("SWEETS", _db.MenuCategories.AsNoTracking().Single(x => x.Id == 2).Name);
    }

    [Fact]
    public async Task A_category_cannot_be_moved_under_itself_a_missing_parent_or_its_own_descendant()
    {
        Cat(1, "Kök");
        Cat(2, "Uşaq", parent: 1);
        Cat(3, "Nəvə", parent: 2);

        await Assert.ThrowsAsync<BadRequestException>(() => UpdateCat().Handle(UpdateCmd(1, r => r.ParentCategoryId = 1), default));
        await Assert.ThrowsAsync<BadRequestException>(() => UpdateCat().Handle(UpdateCmd(1, r => r.ParentCategoryId = 99), default));
        await Assert.ThrowsAsync<BadRequestException>(() => UpdateCat().Handle(UpdateCmd(1, r => r.ParentCategoryId = 3), default));

        await UpdateCat().Handle(UpdateCmd(3, r => r.ParentCategoryId = 1), default);       // a sibling move is fine
        Assert.Equal(1, _db.MenuCategories.AsNoTracking().Single(x => x.Id == 3).ParentCategoryId);
    }

    [Fact]
    public async Task Updating_a_missing_category_or_one_of_another_company_is_not_found_and_only_a_super_admin_may_name_a_company()
    {
        Cat(1, "Başqa", company: 2);

        await Assert.ThrowsAsync<NotFoundException>(() => UpdateCat().Handle(UpdateCmd(1, company: 2), default));    // asked for company 2, but not a super admin
        await Assert.ThrowsAsync<NotFoundException>(() => UpdateCat().Handle(UpdateCmd(99), default));

        _user.IsSuperAdmin.Returns(true);
        await UpdateCat().Handle(UpdateCmd(1, company: 2), default);
        Assert.Equal("İçkilər", _db.MenuCategories.AsNoTracking().Single().Name);
    }

    [Fact]
    public async Task The_category_list_is_the_companys_by_name_with_the_parent_name()
    {
        Cat(1, "Yeməklər");
        Cat(2, "Desert", parent: 1);
        Cat(3, "Digər", company: 2);

        var r = await new GetAllMenuCategoriesQueryHandler(new MenuCategoryRepository(_db), _user).Handle(new GetAllMenuCategoriesQuery(), default);

        Assert.Equal(2, r.Count);
        var child = r.Single(x => x.Id == 2);
        Assert.Equal((1, "Yeməklər"), (child.ParentCategoryId, child.ParentCategoryName));
        Assert.Null(r.Single(x => x.Id == 1).ParentCategoryName);
    }

    [Fact]
    public async Task One_category_is_read_with_its_flags_and_the_company_is_taken_from_the_user_unless_a_super_admin_asks()
    {
        Cat(1, "Yeməklər", company: 1);
        Cat(2, "Başqa", company: 2);
        var handler = new GetMenuCategoryByIdQueryHandler(new MenuCategoryRepository(_db), _user);

        Assert.Equal("Yeməklər", (await handler.Handle(new GetMenuCategoryByIdQuery(1, 2), default)).Name);       // the asked company is ignored
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetMenuCategoryByIdQuery(2, 2), default));

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal("Başqa", (await handler.Handle(new GetMenuCategoryByIdQuery(2, 2), default)).Name);
    }

    // ---- menu item types ----

    private CreateMenuItemTypeCommandHandler CreateType() => new(new MenuItemTypeRepository(_db), _user);
    private UpdateMenuItemTypeCommandHandler UpdateType() => new(new MenuItemTypeRepository(_db), _user);
    private DeleteMenuItemTypeCommandHandler DeleteType() => new(new MenuItemTypeRepository(_db), new MenuItemRepository(_db), _user);

    [Fact]
    public async Task An_item_type_is_created_trimmed_and_the_same_name_in_any_case_is_refused()
    {
        var made = await CreateType().Handle(new CreateMenuItemTypeCommand(new CreateMenuItemTypeRequest { Name = "  Yemək " }), default);

        Assert.Equal(("Yemək", true), (made.Name, made.IsActive));
        Assert.Equal(1, _db.MenuItemTypes.Count());
        await Assert.ThrowsAsync<BadRequestException>(() => CreateType().Handle(new CreateMenuItemTypeCommand(new CreateMenuItemTypeRequest { Name = "YEMƏK".ToLower().Replace("ə", "ə") }), default));
    }

    [Fact]
    public async Task Another_companys_item_type_with_the_same_name_does_not_clash()
    {
        _db.MenuItemTypes.Add(new MenuItemType { Id = 1, CompanyId = 2, Name = "Yemək" });
        _db.SaveChanges();

        await CreateType().Handle(new CreateMenuItemTypeCommand(new CreateMenuItemTypeRequest { Name = "Yemək" }), default);

        Assert.Equal(2, _db.MenuItemTypes.Count());
    }

    [Fact]
    public async Task An_item_type_can_be_renamed_and_switched_off_but_not_onto_another_types_name()
    {
        _db.MenuItemTypes.Add(new MenuItemType { Id = 1, CompanyId = 1, Name = "Yemək" });
        _db.MenuItemTypes.Add(new MenuItemType { Id = 2, CompanyId = 1, Name = "İçki" });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => UpdateType().Handle(new UpdateMenuItemTypeCommand(new UpdateMenuItemTypeRequest { Id = 2, Name = "yemək" }), default));
        var r = await UpdateType().Handle(new UpdateMenuItemTypeCommand(new UpdateMenuItemTypeRequest { Id = 2, Name = " İçki ", IsActive = false }), default);   // its own name is no clash

        Assert.Equal(("İçki", false), (r.Name, r.IsActive));
        Assert.False(_db.MenuItemTypes.AsNoTracking().Single(x => x.Id == 2).IsActive);
        await Assert.ThrowsAsync<NotFoundException>(() => UpdateType().Handle(new UpdateMenuItemTypeCommand(new UpdateMenuItemTypeRequest { Id = 99, Name = "x" }), default));
    }

    [Fact]
    public async Task An_item_type_in_use_by_a_menu_item_cannot_be_deleted_but_an_unused_one_can()
    {
        _db.MenuItemTypes.Add(new MenuItemType { Id = 1, CompanyId = 1, Name = "Yemək" });
        _db.MenuItemTypes.Add(new MenuItemType { Id = 2, CompanyId = 1, Name = "İçki" });
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Plov", ItemTypeId = 1 });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => DeleteType().Handle(new DeleteMenuItemTypeCommand(1), default));
        await DeleteType().Handle(new DeleteMenuItemTypeCommand(2), default);

        Assert.Equal(new[] { 1 }, _db.MenuItemTypes.Select(x => x.Id).ToArray());
        await Assert.ThrowsAsync<NotFoundException>(() => DeleteType().Handle(new DeleteMenuItemTypeCommand(2), default));
    }

    [Fact]
    public async Task The_item_type_list_is_only_the_companys()
    {
        _db.MenuItemTypes.Add(new MenuItemType { Id = 1, CompanyId = 1, Name = "Yemək" });
        _db.MenuItemTypes.Add(new MenuItemType { Id = 2, CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();

        var r = await new GetAllMenuItemTypesQueryHandler(new MenuItemTypeRepository(_db), _user).Handle(new GetAllMenuItemTypesQuery(), default);

        Assert.Equal("Yemək", Assert.Single(r).Name);
    }

    // ---- printer stations ----

    private CreatePrinterStationTypeCommandHandler CreateStation() => new(new PrinterStationTypeRepository(_db), _user);
    private UpdatePrinterStationTypeCommandHandler UpdateStation() => new(new PrinterStationTypeRepository(_db), _user);
    private DeletePrinterStationTypeCommandHandler DeleteStation() => new(new PrinterStationTypeRepository(_db), new PrinterRepository(_db), _user);

    [Fact]
    public async Task A_station_is_created_trimmed_and_a_second_with_the_same_name_is_refused()
    {
        var made = await CreateStation().Handle(new CreatePrinterStationTypeCommand(new CreatePrinterStationTypeRequest { Name = " Mətbəx " }), default);

        Assert.Equal(("Mətbəx", true), (made.Name, made.IsActive));
        await Assert.ThrowsAsync<BadRequestException>(() => CreateStation().Handle(new CreatePrinterStationTypeCommand(new CreatePrinterStationTypeRequest { Name = "MƏTBƏX".ToLower() }), default));
    }

    [Fact]
    public async Task A_station_can_be_renamed_and_switched_off_but_not_onto_another_stations_name()
    {
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 1, CompanyId = 1, Name = "Mətbəx" });
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 2, CompanyId = 1, Name = "Bar" });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => UpdateStation().Handle(new UpdatePrinterStationTypeCommand(new UpdatePrinterStationTypeRequest { Id = 2, Name = "mətbəx" }), default));
        var r = await UpdateStation().Handle(new UpdatePrinterStationTypeCommand(new UpdatePrinterStationTypeRequest { Id = 2, Name = "Bar", IsActive = false }), default);

        Assert.False(r.IsActive);
        await Assert.ThrowsAsync<NotFoundException>(() => UpdateStation().Handle(new UpdatePrinterStationTypeCommand(new UpdatePrinterStationTypeRequest { Id = 99, Name = "x" }), default));
    }

    [Fact]
    public async Task A_station_used_by_a_printer_cannot_be_deleted_but_an_unused_one_can()
    {
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 1, CompanyId = 1, Name = "Mətbəx" });
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 2, CompanyId = 1, Name = "Bar" });
        _db.Printers.Add(new Printer { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "P1", StationTypeId = 1, IpAddress = "10.0.0.5" });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => DeleteStation().Handle(new DeletePrinterStationTypeCommand(1), default));
        await DeleteStation().Handle(new DeletePrinterStationTypeCommand(2), default);

        Assert.Equal(new[] { 1 }, _db.PrinterStationTypes.Select(x => x.Id).ToArray());
        await Assert.ThrowsAsync<NotFoundException>(() => DeleteStation().Handle(new DeletePrinterStationTypeCommand(2), default));
    }

    [Fact]
    public async Task The_station_list_is_only_the_companys()
    {
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 1, CompanyId = 1, Name = "Mətbəx" });
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 2, CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();

        var r = await new GetAllPrinterStationTypesQueryHandler(new PrinterStationTypeRepository(_db), _user).Handle(new GetAllPrinterStationTypesQuery(), default);

        Assert.Equal("Mətbəx", Assert.Single(r).Name);
    }
}
