using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Cash.Commands.SaveStoreRegister;
using Application.StoreMode.Cash.Queries.GetStoreRegisters;
using Application.StoreMode.Catalog.Commands.SaveStoreCategory;
using Application.StoreMode.Catalog.Queries.GetStoreCategories;
using Application.StoreMode.Dtos.Request;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The store's product categories and its tills, on the real repositories.</summary>
public class StoreCategoriesAndRegistersTests
{
    private const int Company = 1;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreCustomerRepository _customers;
    private readonly StoreAccessService _access;

    public StoreCategoriesAndRegistersTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _customers = new StoreCustomerRepository(_db);
        _access = new StoreAccessService(new StoreAccessRepository(_db), _user);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Restaurants.Add(new Restaurant { Id = 3, CompanyId = 2, Name = "Başqa" });
        _db.Warehouses.Add(new Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "Mərkəz anbarı" });
        _db.Warehouses.Add(new Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "Sahil anbarı" });
        _db.Warehouses.Add(new Warehouse { Id = 3, CompanyId = 2, RestaurantId = 3, Name = "Başqa anbar" });
        _db.SaveChanges();
    }

    // ---- categories ----

    private SaveStoreCategoryCommandHandler SaveCategory() => new(_store, _user);

    private static SaveStoreCategoryRequest Cat(string name, int? parent = null, bool active = true, bool bonus = true)
        => new() { Name = name, ParentCategoryId = parent, IsActive = active, EarnsBonus = bonus };

    [Fact]
    public async Task A_new_category_is_saved_trimmed_for_the_company_with_the_creator()
    {
        var saved = await SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("  Süd məhsulları ", bonus: false)), default);

        Assert.Equal(("Süd məhsulları", true, false), (saved.Name, saved.IsActive, saved.EarnsBonus));
        var row = _db.StoreCategories.Single();
        Assert.Equal((Company, 7), (row.CompanyId, row.CreatedByUserId));
    }

    [Fact]
    public async Task Saving_with_an_id_changes_that_category_and_a_foreign_or_missing_one_is_not_found()
    {
        var first = await SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("Köhnə")), default);
        _db.StoreCategories.Add(new StoreCategory { Id = 90, CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();

        var changed = await SaveCategory().Handle(new SaveStoreCategoryCommand(first.Id, Cat("Yeni", active: false)), default);

        Assert.Equal(first.Id, changed.Id);
        Assert.Equal(("Yeni", false), (changed.Name, changed.IsActive));
        Assert.Equal(2, _db.StoreCategories.Count());
        await Assert.ThrowsAsync<NotFoundException>(() => SaveCategory().Handle(new SaveStoreCategoryCommand(90, Cat("Oğurla")), default));
        await Assert.ThrowsAsync<NotFoundException>(() => SaveCategory().Handle(new SaveStoreCategoryCommand(999, Cat("Yox")), default));
        Assert.Equal("Başqa", _db.StoreCategories.Single(c => c.Id == 90).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_category_needs_a_name(string name)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat(name)), default));
        Assert.Empty(_db.StoreCategories);
    }

    [Fact]
    public async Task A_sub_category_needs_a_parent_of_the_company_and_cannot_be_its_own_parent()
    {
        var parent = await SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("Ana")), default);
        _db.StoreCategories.Add(new StoreCategory { Id = 90, CompanyId = 2, Name = "Başqa ana" });
        _db.SaveChanges();

        var child = await SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("Alt", parent.Id)), default);

        Assert.Equal(parent.Id, child.ParentCategoryId);
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("X", 999)), default));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("X", 90)), default));   // another company's
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCategory().Handle(new SaveStoreCategoryCommand(child.Id, Cat("Alt", child.Id)), default));
    }

    [Fact]
    public async Task The_category_list_is_the_companys_own_ordered_by_name()
    {
        await SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("B")), default);
        await SaveCategory().Handle(new SaveStoreCategoryCommand(null, Cat("A")), default);
        _db.StoreCategories.Add(new StoreCategory { CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();

        var list = await new GetStoreCategoriesQueryHandler(_store, _user).Handle(new GetStoreCategoriesQuery(), default);

        Assert.Equal(new[] { "A", "B" }, list.Select(c => c.Name).ToArray());
    }

    // ---- registers ----

    private SaveStoreRegisterCommandHandler SaveRegister() => new(_store, _customers, _user);
    private GetStoreRegistersQueryHandler Registers() => new(_store, _customers, _user, _access);

    private static SaveStoreCashRegisterRequest Reg(string name, int branch = 1, int warehouse = 1, bool active = true)
        => new() { Name = name, RestaurantId = branch, WarehouseId = warehouse, IsActive = active };

    [Fact]
    public async Task A_new_till_is_saved_with_its_branch_and_warehouse_names_and_no_fiscal_device()
    {
        var saved = await SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg("  Kassa 1 ")), default);

        Assert.Equal(("Kassa 1", "Mərkəz", "Mərkəz anbarı", false), (saved.Name, saved.RestaurantName, saved.WarehouseName, saved.HasFiscalDevice));
        Assert.Equal((Company, 7), (_db.StoreCashRegisters.Single().CompanyId, _db.StoreCashRegisters.Single().CreatedByUserId));
    }

    [Fact]
    public async Task A_till_needs_a_name_a_branch_of_the_company_and_a_warehouse_of_that_branch()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg(" ")), default));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg("K", branch: 3, warehouse: 3)), default));   // another company's branch
        await Assert.ThrowsAsync<BadRequestException>(() => SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg("K", branch: 1, warehouse: 2)), default));   // warehouse of another branch
        await Assert.ThrowsAsync<BadRequestException>(() => SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg("K", branch: 1, warehouse: 3)), default));   // warehouse of another company
        Assert.Empty(_db.StoreCashRegisters);
    }

    [Fact]
    public async Task A_till_can_be_renamed_and_moved_while_no_shift_is_open_and_a_missing_till_is_not_found()
    {
        var saved = await SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg("K1")), default);

        var changed = await SaveRegister().Handle(new SaveStoreRegisterCommand(saved.Id, Reg("K1-yeni", branch: 2, warehouse: 2, active: false)), default);

        Assert.Equal(("K1-yeni", "Sahil anbarı", false), (changed.Name, changed.WarehouseName, changed.IsActive));
        Assert.Single(_db.StoreCashRegisters);
        await Assert.ThrowsAsync<NotFoundException>(() => SaveRegister().Handle(new SaveStoreRegisterCommand(999, Reg("K")), default));
    }

    [Fact]
    public async Task The_warehouse_of_a_till_with_an_open_shift_cannot_change_but_its_name_can()
    {
        var saved = await SaveRegister().Handle(new SaveStoreRegisterCommand(null, Reg("K1")), default);
        _db.StoreCashShifts.Add(new StoreCashShift { CompanyId = Company, StoreCashRegisterId = saved.Id, RestaurantId = 1, CashierUserId = 7 });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => SaveRegister().Handle(new SaveStoreRegisterCommand(saved.Id, Reg("K1", branch: 2, warehouse: 2)), default));
        var renamed = await SaveRegister().Handle(new SaveStoreRegisterCommand(saved.Id, Reg("Baş kassa")), default);

        Assert.Equal("Baş kassa", renamed.Name);
        Assert.Equal(1, _db.StoreCashRegisters.Single().WarehouseId);
    }

    [Fact]
    public async Task The_till_list_shows_the_open_shift_the_cashier_and_whether_the_branch_has_a_fiscal_device()
    {
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "A" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "B" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 3, CompanyId = 2, RestaurantId = 3, WarehouseId = 3, Name = "Başqa" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7 });
        _db.FiscalDevices.Add(new FiscalDevice { CompanyId = Company, RestaurantId = 1, Name = "Nəzarət", IsActive = true });
        _db.FiscalDevices.Add(new FiscalDevice { CompanyId = Company, RestaurantId = 2, Name = "Söndürülüb", IsActive = false });
        _db.SaveChanges();

        var list = await Registers().Handle(new GetStoreRegistersQuery(null), default);

        Assert.Equal(new[] { "A", "B" }, list.Select(r => r.Name).ToArray());
        Assert.Equal((1, true), (list[0].OpenShiftId, list[0].HasFiscalDevice));
        Assert.Equal((null, false), (list[1].OpenShiftId, list[1].HasFiscalDevice));   // an inactive device does not count
        Assert.Single(await Registers().Handle(new GetStoreRegistersQuery(2), default));
    }

    [Fact]
    public async Task A_user_limited_to_some_branches_sees_only_the_tills_of_those_branches()
    {
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "A" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "B" });
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();

        var list = await Registers().Handle(new GetStoreRegistersQuery(null), default);

        Assert.Equal(new[] { "B" }, list.Select(r => r.Name).ToArray());
    }
}
