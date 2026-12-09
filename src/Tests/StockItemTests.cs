using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StockItem.Commands.Create;
using Application.StockItem.Commands.Delete;
using Application.StockItem.Commands.Patch;
using Application.StockItem.Commands.Update;
using Application.StockItem.Dtos.Request;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Item = Domain.Entities.WarehouseAndStock.StockItem;

namespace Tests;

public class StockItemTests
{
    private readonly IStockItemRepository _items = Substitute.For<IStockItemRepository>();
    private readonly IStockCategoryRepository _categories = Substitute.For<IStockCategoryRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IBarcodeCatalog _catalog = Substitute.For<IBarcodeCatalog>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    public StockItemTests()
    {
        _user.CompanyId.Returns(1);
        _categories.ExistsInCompanyAsync(4, 1, Arg.Any<CancellationToken>()).Returns(true);
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 2, CompanyId = 1 });
        _restaurants.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 3, CompanyId = 2 });
        _mapper.Map<Item>(Arg.Any<object>()).Returns(c =>
        {
            var r = (StockItemRequest)c[0];
            return new Item { Id = 77, Name = r.Name, Barcode = r.Barcode, CompanyId = r.CompanyId, CategoryId = r.CategoryId, Type = r.Type, Unit = r.Unit };
        });
    }

    private static StockItemRequest Req(Action<StockItemRequest>? tweak = null)
    {
        var r = new StockItemRequest { Name = "Flour", Barcode = "123", CategoryId = 4, Type = StockItemType.RawMaterial, Unit = UnitOfMeasure.Kg };
        tweak?.Invoke(r);
        return r;
    }

    private Task<Application.Common.Responce.BaseResponse<int>> Create(Action<StockItemRequest>? tweak = null)
        => new CreateStockItemCommandHandler(_items, _categories, _restaurants, _user, _audit, _mapper,
            NullLogger<CreateStockItemCommandHandler>.Instance, _catalog).Handle(new CreateStockItemCommand(Req(tweak)), default);

    [Fact]
    public async Task A_stock_item_is_created_under_the_callers_company_and_its_barcode_is_taught_to_the_catalog()
    {
        var r = await Create();

        Assert.True(r.Success);
        Assert.Equal(77, r.Data);
        await _items.Received(1).AddAsync(Arg.Is<Item>(i => i.CompanyId == 1 && i.Name == "Flour"), Arg.Any<CancellationToken>());
        await _catalog.Received(1).RememberAsync("123", "Flour", (int)StockItemType.RawMaterial, (int)UnitOfMeasure.Kg, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_tenant_admin_cannot_create_in_another_company()
    {
        _categories.ExistsInCompanyAsync(4, 2, Arg.Any<CancellationToken>()).Returns(true);
        await Create(r => r.CompanyId = 2);
        await _items.Received(1).AddAsync(Arg.Is<Item>(i => i.CompanyId == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_a_barcode_the_catalog_is_not_touched_and_a_catalog_failure_does_not_stop_creation()
    {
        await Create(r => r.Barcode = null);
        await _catalog.DidNotReceiveWithAnyArgs().RememberAsync(default!, default!, default, default, default);

        _catalog.RememberAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new Exception("catalog down"));
        Assert.True((await Create()).Success);
    }

    [Fact]
    public async Task An_unknown_category_branch_or_a_taken_barcode_is_refused()
    {
        Assert.False((await Create(r => r.CategoryId = 99)).Success);
        Assert.False((await Create(r => r.RestaurantId = 3)).Success);
        Assert.False((await Create(r => r.RestaurantId = 99)).Success);
        _items.BarcodeExistsAsync("123", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Create()).Success);
        await _items.DidNotReceive().AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
    }

    // ---- update ----

    private Item Existing(string? barcode = "123")
    {
        var item = new Item { Id = 5, CompanyId = 1, Name = "Old", Barcode = barcode, CategoryId = 4, Description = "d", MinimumStock = 3 };
        _items.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(item);
        return item;
    }

    private Task<Application.Common.Responce.BaseResponse> Update(int id = 5, Action<StockItemRequest>? tweak = null)
        => new UpdateStockItemCommandHandler(_items, _categories, _restaurants, _audit, NullLogger<UpdateStockItemCommandHandler>.Instance, _user)
            .Handle(new UpdateStockItemCommand(id, Req(tweak)), default);

    [Fact]
    public async Task Updating_changes_the_item_and_keeps_optional_fields_that_were_not_sent()
    {
        var item = Existing();

        var r = await Update(tweak: x => { x.Name = "Flour 2"; x.SalePrice = 3; });

        Assert.True(r.Success);
        Assert.Equal("Flour 2", item.Name);
        Assert.Equal(3, item.SalePrice);
        Assert.Equal("d", item.Description);
        Assert.Equal(3, item.MinimumStock);
        _items.Received(1).Update(item);
    }

    [Fact]
    public async Task A_missing_item_an_unknown_category_or_a_foreign_branch_stops_the_update()
    {
        Assert.False((await Update(99)).Success);
        var item = Existing();
        Assert.False((await Update(tweak: x => x.CategoryId = 99)).Success);
        Assert.False((await Update(tweak: x => x.RestaurantId = 3)).Success);
        Assert.Equal("Old", item.Name);
    }

    [Fact]
    public async Task An_item_of_another_company_is_not_found_for_a_tenant_admin()
    {
        _items.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(new Item { Id = 6, CompanyId = 2 });
        Assert.False((await Update(6)).Success);
    }

    [Fact]
    public async Task Changing_the_barcode_to_one_already_used_is_refused_but_keeping_it_is_fine()
    {
        var item = Existing();
        _items.BarcodeExistsAsync("999", 1, Arg.Any<CancellationToken>()).Returns(true);
        _items.BarcodeExistsAsync("123", 1, Arg.Any<CancellationToken>()).Returns(true);   // its own barcode exists too

        Assert.False((await Update(tweak: x => x.Barcode = "999")).Success);
        Assert.Equal("123", item.Barcode);

        Assert.True((await Update(tweak: x => x.Barcode = "123")).Success);
    }

    // ---- patch ----

    private Task<Application.Common.Responce.BaseResponse> Patch(int id = 5, Action<PatchStockItemRequest>? tweak = null)
    {
        var r = new PatchStockItemRequest();
        tweak?.Invoke(r);
        return new PatchStockItemCommandHandler(_items, _categories, _audit, NullLogger<PatchStockItemCommandHandler>.Instance, _user)
            .Handle(new PatchStockItemCommand(id, r), default);
    }

    [Fact]
    public async Task Patching_changes_only_what_was_sent()
    {
        var item = Existing();

        await Patch(tweak: r => { r.Name = " Sugar "; r.IsActive = false; });

        Assert.Equal("Sugar", item.Name);
        Assert.False(item.IsActive);
        Assert.Equal("123", item.Barcode);
        Assert.Equal(4, item.CategoryId);
    }

    [Fact]
    public async Task Patching_refuses_a_foreign_item_an_unknown_category_and_a_taken_barcode()
    {
        Assert.False((await Patch(99)).Success);
        var item = Existing();
        Assert.False((await Patch(tweak: r => r.CategoryId = 99)).Success);

        _items.BarcodeExistsAsync("999", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Patch(tweak: r => r.Barcode = "999")).Success);
        Assert.Equal("123", item.Barcode);
    }

    // ---- delete ----

    [Fact]
    public async Task Deleting_removes_an_item_of_the_callers_company_only()
    {
        var item = Existing();
        _items.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(new Item { Id = 6, CompanyId = 2 });
        var h = new DeleteStockItemCommandHandler(_items, _audit, NullLogger<DeleteStockItemCommandHandler>.Instance, _user);

        Assert.True((await h.Handle(new DeleteStockItemCommand(5), default)).Success);
        _items.Received(1).Delete(item);

        Assert.False((await h.Handle(new DeleteStockItemCommand(6), default)).Success);
        Assert.False((await h.Handle(new DeleteStockItemCommand(99), default)).Success);
        _items.Received(1).Delete(Arg.Any<Item>());
    }

    [Fact]
    public async Task An_item_that_is_in_use_cannot_be_deleted_and_the_answer_says_why()
    {
        var item = Existing();
        _items.IsInUseAsync(5, Arg.Any<CancellationToken>()).Returns(true);

        var r = await new DeleteStockItemCommandHandler(_items, _audit, NullLogger<DeleteStockItemCommandHandler>.Instance, _user)
            .Handle(new DeleteStockItemCommand(5), default);

        Assert.False(r.Success);
        Assert.Contains("istifadə olunur", r.Message);
        _items.DidNotReceive().Delete(item);
        await _items.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
