using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.MenuItems.Commands.Update;
using Application.MenuItems.Dtos;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>A dish can be on the menu of some branches only; one with no branch is on every menu.</summary>
public class BranchMenuTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public BranchMenuTests()
    {
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.Restaurants.Add(new Restaurant { Id = 3, CompanyId = 2, Name = "Özgə" });
        var category = new MenuCategory { Id = 1, CompanyId = 1, Name = "Əsas" };
        _db.MenuItems.Add(new MenuItem { Id = 1, CompanyId = 1, Name = "Çay", Price = 1, MenuCategory = category });
        var fish = new MenuItem { Id = 2, CompanyId = 1, Name = "Balıq", Price = 10, MenuCategory = category };
        fish.Branches.Add(new MenuItemBranch { CompanyId = 1, RestaurantId = 2 });
        _db.MenuItems.Add(fish);
        _db.SaveChanges();
    }

    [Fact]
    public void A_dish_with_no_branch_is_sold_everywhere_and_an_assigned_one_only_there()
    {
        var items = _db.MenuItems.Include(m => m.Branches).OrderBy(m => m.Id).ToList();

        Assert.Equal((true, true), (items[0].IsSoldIn(1), items[0].IsSoldIn(2)));
        Assert.Equal((false, true), (items[1].IsSoldIn(1), items[1].IsSoldIn(2)));
    }

    [Fact]
    public async Task Food_cost_lists_only_the_dishes_of_the_picked_branch()
    {
        var analytics = new AnalyticsRepository(_db);

        Assert.Equal(2, (await analytics.GetFoodCostAsync(1, default)).Count);
        Assert.Equal("Çay", Assert.Single(await analytics.GetFoodCostAsync(1, default, 1)).MenuItemName);
    }

    [Fact]
    public async Task Changing_the_branches_of_a_dish_saves_exactly_the_new_list()
    {
        var items = new MenuItemRepository(_db);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        var categories = Substitute.For<IMenuCategoryRepository>();
        categories.ExistsByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(true);
        var types = Substitute.For<IMenuItemTypeRepository>();
        types.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(new Domain.Entities.MenuItemType { Id = 1 });
        var components = Substitute.For<IMenuItemSetComponentRepository>();
        components.GetBySetMenuItemIdAsync(2, Arg.Any<CancellationToken>()).Returns(new List<MenuItemSetComponent>());
        var type = new Domain.Entities.MenuItemType { Id = 1, CompanyId = 1, Name = "Məhsul" };
        _db.Add(type);
        _db.MenuItems.Single(m => m.Id == 2).ItemType = type;
        _db.SaveChanges();
        var handler = new UpdateMenuItemCommandHandler(items, categories, types, components, user, Substitute.For<IAuditLogService>(),
            NullLogger<UpdateMenuItemCommandHandler>.Instance);

        async Task<int[]> Save(List<int>? branches)
        {
            await handler.Handle(new UpdateMenuItemCommand(2, new UpdateMenuItemRequest
                { Name = "Balıq", MenuCategoryId = 1, ItemTypeId = 1, IsActive = true, RestaurantIds = branches }), default);
            return _db.MenuItemBranches.AsNoTracking().Where(b => b.MenuItemId == 2).Select(b => b.RestaurantId).OrderBy(x => x).ToArray();
        }

        Assert.Equal(new[] { 1, 2 }, await Save(new() { 1, 2 }));
        Assert.Equal(new[] { 1 }, await Save(new() { 1 }));
        Assert.Equal(new[] { 1 }, await Save(null));       // not sent: left as it was
        Assert.Empty(await Save(new()));                   // every branch again
    }

    [Fact]
    public async Task Only_the_companys_own_branches_can_be_assigned()
    {
        var items = new MenuItemRepository(_db);

        Assert.True(await items.AreCompanyBranchesAsync(1, new[] { 1, 2 }, default));
        Assert.False(await items.AreCompanyBranchesAsync(1, new[] { 1, 3 }, default));
    }
}
