using Domain.Entities;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>A set's parts are filtered by branch, so every query that loads them must bring their branches along.</summary>
public class SetComponentBranchLoadingTests
{
    private readonly string _name = Guid.NewGuid().ToString();

    private AppDbContext Context() => new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_name).Options);

    public SetComponentBranchLoadingTests()
    {
        using var db = Context();
        var part = new MenuItem { Id = 2, CompanyId = 1, Name = "Fish" };
        part.Branches.Add(new MenuItemBranch { CompanyId = 1, MenuItemId = 2, RestaurantId = 4 });
        var set = new MenuItem { Id = 1, CompanyId = 1, Name = "Set", IsSet = true, MenuCategory = new MenuCategory { Id = 1, CompanyId = 1, Name = "Setlər" }, ItemType = new MenuItemType { Id = 1, CompanyId = 1, Name = "Yemək" } };
        set.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = 2, ComponentMenuItem = part, Quantity = 1 });
        db.MenuItems.Add(set);
        db.SaveChanges();
    }

    private static void SoldOnlyInBranch4(MenuItem set)
    {
        var part = Assert.Single(set.SetComponents).ComponentMenuItem;
        Assert.True(part.IsSoldIn(4));
        Assert.False(part.IsSoldIn(3));
    }

    [Fact]
    public async Task Reading_one_product_brings_the_branches_of_its_parts()
    {
        using var db = Context();
        SoldOnlyInBranch4((await new MenuItemRepository(db).GetByIdAsync(1, 1, default))!);
    }

    [Fact]
    public async Task Reading_several_products_brings_the_branches_of_their_parts()
    {
        using var db = Context();
        SoldOnlyInBranch4(Assert.Single(await new MenuItemRepository(db).GetByIdsAsync(new[] { 1 }, 1, default)));
    }
}
