using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.MenuItems.Commands.Update;
using Application.MenuItems.Dtos;
using Domain.Constants;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class UpdateMenuItemTests
{
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly IMenuCategoryRepository _cats = Substitute.For<IMenuCategoryRepository>();
    private readonly IMenuItemTypeRepository _types = Substitute.For<IMenuItemTypeRepository>();
    private readonly IMenuItemSetComponentRepository _components = Substitute.For<IMenuItemSetComponentRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly MenuItem _item = new() { Id = 5, CompanyId = 1, Name = "Old", MenuCategoryId = 2, Price = 10, PurchasePrice = 4, IsActive = true, WeightCode = "1-000005" };

    public UpdateMenuItemTests()
    {
        _user.CompanyId.Returns(1);
        _items.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(_item);
        _cats.ExistsByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(true);
        _types.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(new MenuItemType { Id = 4 });
        _components.GetBySetMenuItemIdAsync(5, Arg.Any<CancellationToken>()).Returns(new List<MenuItemSetComponent>());
    }

    private Task Run(Action<UpdateMenuItemRequest>? tweak = null, int id = 5)
    {
        var r = new UpdateMenuItemRequest { Name = " New ", Price = 15, PurchasePrice = 6, MenuCategoryId = 2, ItemTypeId = 4, IsActive = false, Portion = " " };
        tweak?.Invoke(r);
        return new UpdateMenuItemCommandHandler(_items, _cats, _types, _components, _user, Substitute.For<IAuditLogService>(),
            NullLogger<UpdateMenuItemCommandHandler>.Instance).Handle(new UpdateMenuItemCommand(id, r), default);
    }

    [Fact]
    public async Task Without_the_price_permission_prices_stay_but_other_fields_change()
    {
        await Run();

        Assert.Equal("New", _item.Name);
        Assert.False(_item.IsActive);
        Assert.Null(_item.Portion);
        Assert.Equal(10, _item.Price);
        Assert.Equal(4, _item.PurchasePrice);
        _items.Received(1).Update(_item);
    }

    [Fact]
    public async Task With_the_price_permission_prices_change()
    {
        _user.HasPermission(AppPermissions.PosOverridePrice).Returns(true);
        await Run();
        Assert.Equal(15, _item.Price);
        Assert.Equal(6, _item.PurchasePrice);
    }

    [Fact]
    public async Task Missing_company_item_category_or_type_are_refused()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Run(id: 77));
        await Assert.ThrowsAsync<NotFoundException>(() => Run(r => r.MenuCategoryId = 99));
        await Assert.ThrowsAsync<NotFoundException>(() => Run(r => r.ItemTypeId = 99));
        _user.CompanyId.Returns(0);
        await Assert.ThrowsAsync<BadRequestException>(() => Run());
    }

    [Fact]
    public async Task A_name_used_by_another_item_is_refused_but_keeping_its_own_name_is_fine()
    {
        _items.ExistsByNameAsync(1, 2, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => Run());

        await Run(r => r.Name = " old ");   // same item, same category, only the case differs
        Assert.Equal("old", _item.Name);
    }

    [Fact]
    public async Task The_weight_code_changes_only_when_asked()
    {
        await Run();
        Assert.Equal("1-000005", _item.WeightCode);

        await Run(r => r.ResetWeightCode = true);
        Assert.StartsWith("1-000005-", _item.WeightCode);
    }

    [Fact]
    public async Task A_sets_components_are_replaced_and_dropped_when_it_stops_being_a_set()
    {
        var old = new List<MenuItemSetComponent> { new() { ComponentMenuItemId = 1 } };
        _components.GetBySetMenuItemIdAsync(5, Arg.Any<CancellationToken>()).Returns(old);

        await Run(r => { r.IsSet = true; r.SetComponents = [new SetComponentInput { ComponentMenuItemId = 8, Quantity = 0, Limit = 0 }]; });

        _components.Received(1).RemoveRange(old);
        await _components.Received(1).AddAsync(
            Arg.Is<MenuItemSetComponent>(c => c.SetMenuItemId == 5 && c.ComponentMenuItemId == 8 && c.Quantity == 1 && c.Limit == null),
            Arg.Any<CancellationToken>());

        _components.ClearReceivedCalls();
        await Run(r => { r.IsSet = false; r.SetComponents = [new SetComponentInput { ComponentMenuItemId = 8 }]; });
        _components.Received(1).RemoveRange(old);
        await _components.DidNotReceive().AddAsync(Arg.Any<MenuItemSetComponent>(), Arg.Any<CancellationToken>());
    }
}
