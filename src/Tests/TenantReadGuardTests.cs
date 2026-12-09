using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.MenuItems.Queries.GetSetComponents;
using Application.RestaurantSettings.Queries;
using Domain.Entities;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Reads by id must not show another company's data: an id from elsewhere looks like a missing record.</summary>
public class TenantReadGuardTests
{
    private static ICurrentUserService User(int companyId, bool canAccessOthers = false)
    {
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(companyId);
        user.IsSuperAdmin.Returns(canAccessOthers);
        return user;
    }

    [Fact]
    public async Task Set_components_of_another_companys_item_are_not_shown()
    {
        var components = Substitute.For<IMenuItemSetComponentRepository>();
        var items = Substitute.For<IMenuItemRepository>();
        items.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns((MenuItem?)null); // item 7 belongs to company 2
        var handler = new GetMenuItemSetComponentsQueryHandler(components, items, User(1));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetMenuItemSetComponentsQuery(7), default));

        await components.DidNotReceiveWithAnyArgs().GetBySetMenuItemIdAsync(default, default);
    }

    [Fact]
    public async Task Set_components_of_the_own_item_are_listed()
    {
        var components = Substitute.For<IMenuItemSetComponentRepository>();
        var items = Substitute.For<IMenuItemRepository>();
        items.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns(new MenuItem { Id = 7 });
        components.GetBySetMenuItemIdAsync(7, Arg.Any<CancellationToken>()).Returns(new List<MenuItemSetComponent>
        {
            new() { ComponentMenuItemId = 9, Quantity = 2, ComponentMenuItem = new MenuItem { Id = 9, Name = "Çay", MenuCategoryId = 3 } }
        });
        var handler = new GetMenuItemSetComponentsQueryHandler(components, items, User(1));

        var result = await handler.Handle(new GetMenuItemSetComponentsQuery(7), default);

        var line = Assert.Single(result);
        Assert.Equal("Çay", line.ComponentMenuItemName);
        Assert.Equal(2, line.Quantity);
    }

    [Fact]
    public async Task The_platform_admin_reads_set_components_of_any_company()
    {
        var components = Substitute.For<IMenuItemSetComponentRepository>();
        components.GetBySetMenuItemIdAsync(7, Arg.Any<CancellationToken>()).Returns(new List<MenuItemSetComponent>());
        var handler = new GetMenuItemSetComponentsQueryHandler(components, Substitute.For<IMenuItemRepository>(), User(0, canAccessOthers: true));

        Assert.Empty(await handler.Handle(new GetMenuItemSetComponentsQuery(7), default));
    }

    [Fact]
    public async Task Branch_modules_of_another_company_are_refused_and_never_read()
    {
        var settings = Substitute.For<IRestaurantSettingsRepository>();
        var restaurants = Substitute.For<IRestaurantRepository>();
        restaurants.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 5, CompanyId = 2 });
        var handler = new GetRestaurantModulesQueryHandler(settings, restaurants, User(1));

        var result = await handler.Handle(new GetRestaurantModulesQuery(5), default);

        Assert.False(result.Success);
        await settings.DidNotReceiveWithAnyArgs().GetByRestaurantIdAsync(default, default);
    }

    [Fact]
    public async Task Branch_modules_of_an_unknown_branch_are_refused()
    {
        var restaurants = Substitute.For<IRestaurantRepository>();
        var handler = new GetRestaurantModulesQueryHandler(Substitute.For<IRestaurantSettingsRepository>(), restaurants, User(1));

        Assert.False((await handler.Handle(new GetRestaurantModulesQuery(404), default)).Success);
    }

    [Fact]
    public async Task Branch_modules_of_the_own_company_and_for_the_platform_admin_are_returned()
    {
        var settings = Substitute.For<IRestaurantSettingsRepository>();
        settings.GetByRestaurantIdAsync(5, Arg.Any<CancellationToken>())
            .Returns(new RestaurantSettings { RestaurantId = 5, ModuleAnbar = true });
        var restaurants = Substitute.For<IRestaurantRepository>();
        restaurants.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 5, CompanyId = 2 });

        var own = await new GetRestaurantModulesQueryHandler(settings, restaurants, User(2))
            .Handle(new GetRestaurantModulesQuery(5), default);
        var platform = await new GetRestaurantModulesQueryHandler(settings, restaurants, User(1, canAccessOthers: true))
            .Handle(new GetRestaurantModulesQuery(5), default);

        Assert.True(own.Data!.ModuleAnbar);
        Assert.True(platform.Data!.ModuleAnbar);
    }
}
