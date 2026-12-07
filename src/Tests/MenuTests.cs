using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.MenuCategories.Commands.Create;
using Application.MenuCategories.Commands.Delete;
using Application.MenuCategories.Dtos;
using Application.MenuItems.Commands.Create;
using Application.MenuItems.Commands.Delete;
using Application.MenuItems.Dtos;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class MenuTests
{
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly IMenuCategoryRepository _cats = Substitute.For<IMenuCategoryRepository>();
    private readonly IMenuItemTypeRepository _types = Substitute.For<IMenuItemTypeRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    public MenuTests()
    {
        _user.CompanyId.Returns(1);
        _cats.ExistsByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(true);
        _cats.GetParentMapAsync(1, Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int?> { [2] = null });
        _types.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(new MenuItemType { Id = 4 });
    }

    private CreateMenuItemCommandHandler ItemHandler()
        => new(_items, _cats, _types, _user, _audit, NullLogger<CreateMenuItemCommandHandler>.Instance);

    private static CreateMenuItemCommand ItemCmd(Action<CreateMenuItemRequest>? tweak = null)
    {
        var r = new CreateMenuItemRequest { Name = " Plov ", Price = 9, MenuCategoryId = 2, ItemTypeId = 4, Portion = " ", Barcode = " 123 " };
        tweak?.Invoke(r);
        return new CreateMenuItemCommand(r);
    }

    [Fact]
    public async Task A_menu_item_is_created_active_trimmed_and_gets_a_weight_code()
    {
        MenuItem? saved = null;
        await _items.AddAsync(Arg.Do<MenuItem>(m => { saved = m; m.Id = 12; }), Arg.Any<CancellationToken>());

        var id = await ItemHandler().Handle(ItemCmd(), default);

        Assert.Equal(12, id);
        Assert.NotNull(saved);
        Assert.Equal("Plov", saved!.Name);
        Assert.Null(saved.Portion);
        Assert.Equal("123", saved.Barcode);
        Assert.True(saved.IsActive);
        Assert.Equal(1, saved.CompanyId);
        Assert.Equal("1-000012", saved.WeightCode);
        await _items.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_a_company_nothing_is_created()
    {
        _user.CompanyId.Returns(0);
        await Assert.ThrowsAsync<BadRequestException>(() => ItemHandler().Handle(ItemCmd(), default));
    }

    [Fact]
    public async Task An_unknown_category_or_type_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ItemHandler().Handle(ItemCmd(r => r.MenuCategoryId = 99), default));
        await Assert.ThrowsAsync<NotFoundException>(() => ItemHandler().Handle(ItemCmd(r => r.ItemTypeId = 99), default));
        await _items.DidNotReceive().AddAsync(Arg.Any<MenuItem>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_duplicate_name_in_the_category_is_refused()
    {
        _items.ExistsByNameAsync(1, 2, "Plov", Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => ItemHandler().Handle(ItemCmd(), default));
    }

    [Fact]
    public async Task Set_components_are_deduplicated_and_their_quantity_and_limit_are_fixed()
    {
        MenuItem? saved = null;
        await _items.AddAsync(Arg.Do<MenuItem>(m => { saved = m; m.Id = 1; }), Arg.Any<CancellationToken>());

        await ItemHandler().Handle(ItemCmd(r =>
        {
            r.IsSet = true;
            r.SetComponents =
            [
                new SetComponentInput { ComponentMenuItemId = 7, Quantity = 0, Limit = 0, CategoryMaxPick = 0 },
                new SetComponentInput { ComponentMenuItemId = 7, Quantity = 5 },
                new SetComponentInput { ComponentMenuItemId = 8, Quantity = 3, Limit = 2, CategoryMaxPick = 2 },
            ];
        }), default);

        Assert.Equal(2, saved!.SetComponents.Count);
        var a = saved.SetComponents.Single(c => c.ComponentMenuItemId == 7);
        Assert.Equal(1, a.Quantity);
        Assert.Null(a.Limit);
        Assert.Null(a.CategoryMaxPick);
        var b = saved.SetComponents.Single(c => c.ComponentMenuItemId == 8);
        Assert.Equal(3, b.Limit);          // a limit under the default quantity is raised to it
        Assert.Equal(2, b.CategoryMaxPick);
    }

    [Fact]
    public async Task Components_are_ignored_when_the_item_is_not_a_set()
    {
        MenuItem? saved = null;
        await _items.AddAsync(Arg.Do<MenuItem>(m => { saved = m; m.Id = 1; }), Arg.Any<CancellationToken>());
        await ItemHandler().Handle(ItemCmd(r => r.SetComponents = [new SetComponentInput { ComponentMenuItemId = 7 }]), default);
        Assert.Empty(saved!.SetComponents);
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_undo_the_creation()
    {
        _items.AddAsync(Arg.Do<MenuItem>(m => m.Id = 3), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("audit down"));
        Assert.Equal(3, await ItemHandler().Handle(ItemCmd(), default));
    }

    [Fact]
    public async Task Deleting_a_menu_item_removes_only_one_of_the_callers_company()
    {
        var item = new MenuItem { Id = 5, CompanyId = 1, Name = "X" };
        _items.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(item);
        var h = new DeleteMenuItemCommandHandler(_items, _user, _audit, NullLogger<DeleteMenuItemCommandHandler>.Instance);

        await h.Handle(new DeleteMenuItemCommand(5), default);
        _items.Received(1).Delete(item);

        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new DeleteMenuItemCommand(6), default));
        _user.CompanyId.Returns(0);
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new DeleteMenuItemCommand(5), default));
    }

    private CreateMenuCategoryCommandHandler CatHandler()
        => new(_cats, _user, _audit, NullLogger<CreateMenuCategoryCommandHandler>.Instance);

    private static CreateMenuCategoryCommand CatCmd(string name = " Soups ", int? parent = null)
        => new(new CreateMenuCategoryRequest { Name = name, Description = " ", ParentCategoryId = parent });

    [Fact]
    public async Task A_category_is_created_active_and_trimmed()
    {
        MenuCategory? saved = null;
        await _cats.AddAsync(Arg.Do<MenuCategory>(c => { saved = c; c.Id = 9; }), Arg.Any<CancellationToken>());

        Assert.Equal(9, await CatHandler().Handle(CatCmd(), default));
        Assert.Equal("Soups", saved!.Name);
        Assert.Null(saved.Description);
        Assert.True(saved.IsActive);
        Assert.Equal(1, saved.CompanyId);
    }

    [Fact]
    public async Task A_category_needs_a_company_a_unique_name_and_a_real_parent()
    {
        _cats.ExistsByNameAsync(1, "Soups", Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => CatHandler().Handle(CatCmd(), default));
        await Assert.ThrowsAsync<BadRequestException>(() => CatHandler().Handle(CatCmd("Other", parent: 99), default));

        await CatHandler().Handle(CatCmd("Child", parent: 2), default);
        await _cats.Received(1).AddAsync(Arg.Is<MenuCategory>(c => c.ParentCategoryId == 2), Arg.Any<CancellationToken>());

        _user.CompanyId.Returns(0);
        await Assert.ThrowsAsync<BadRequestException>(() => CatHandler().Handle(CatCmd("Z"), default));
    }

    [Fact]
    public async Task A_category_with_sub_categories_or_items_cannot_be_deleted()
    {
        var cat = new MenuCategory { Id = 2, CompanyId = 1, Name = "C" };
        _cats.GetByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(cat);
        var h = new DeleteMenuCategoryCommandHandler(_cats, _audit, NullLogger<DeleteMenuCategoryCommandHandler>.Instance, _user);

        _cats.HasSubCategoriesAsync(2, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new DeleteMenuCategoryCommand(2, 1), default));

        _cats.HasSubCategoriesAsync(2, Arg.Any<CancellationToken>()).Returns(false);
        _cats.HasMenuItemsAsync(2, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new DeleteMenuCategoryCommand(2, 1), default));
        _cats.DidNotReceive().Delete(Arg.Any<MenuCategory>());

        _cats.HasMenuItemsAsync(2, Arg.Any<CancellationToken>()).Returns(false);
        await h.Handle(new DeleteMenuCategoryCommand(2, 1), default);
        _cats.Received(1).Delete(cat);

        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new DeleteMenuCategoryCommand(50, 1), default));
    }
}
