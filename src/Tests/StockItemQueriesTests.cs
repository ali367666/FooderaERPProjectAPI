using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Models;
using Application.StockItem.Dtos.Request;
using Application.StockItem.Dtos.Response;
using Application.StockItem.Queries;
using Application.StockItem.Queries.GetByCompanyId;
using Application.StockItem.Queries.GetById;
using Application.StockItem.Queries.GetStockItemCards;
using Application.StockItem.Queries.LookupStockItemBarcode;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Item = Domain.Entities.WarehouseAndStock.StockItem;

namespace Tests;

public class StockItemQueriesTests
{
    private readonly IStockItemRepository _items = Substitute.For<IStockItemRepository>();
    private readonly IBarcodeCatalog _catalog = Substitute.For<IBarcodeCatalog>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    public StockItemQueriesTests()
    {
        _user.CompanyId.Returns(1);
        _mapper.Map<List<StockItemResponse>>(Arg.Any<object>()).Returns(c =>
            ((List<Item>)c[0]).Select(i => new StockItemResponse { Id = i.Id, Name = i.Name, CompanyId = i.CompanyId, IsActive = i.IsActive, MinimumStock = i.MinimumStock }).ToList());
        _mapper.Map<StockItemResponse>(Arg.Any<object>()).Returns(c =>
        {
            var i = (Item)c[0];
            return new StockItemResponse { Id = i.Id, Name = i.Name, CompanyId = i.CompanyId };
        });
    }

    private static Item Stock(int id, int companyId = 1, bool active = true, decimal min = 0) =>
        new() { Id = id, Name = $"Item{id}", CompanyId = companyId, IsActive = active, MinimumStock = min };

    private GetAllStockItemsQueryHandler All() => new(_items, _user, _mapper, NullLogger<GetAllStockItemsQueryHandler>.Instance);

    [Fact]
    public async Task The_list_marks_an_active_item_critical_only_when_it_has_a_minimum_and_is_below_it()
    {
        _items.GetAllAsync(Arg.Any<GetAllStockItemsRequest>(), Arg.Any<CancellationToken>())
            .Returns(new List<Item> { Stock(1, min: 10), Stock(2, min: 10), Stock(3, min: 0), Stock(4, active: false, min: 10), Stock(5, min: 10) });
        _items.GetStockQuantitiesAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, decimal> { [1] = 4m, [2] = 10m, [3] = 0m, [4] = 1m });   // item 5 has no stock rows

        var r = await All().Handle(new GetAllStockItemsQuery(new GetAllStockItemsRequest()), default);

        var by = r.Data!.ToDictionary(x => x.Id);
        Assert.True(by[1].IsCritical);          // 4 < 10
        Assert.False(by[2].IsCritical);         // exactly at the minimum
        Assert.False(by[3].IsCritical);         // no minimum set
        Assert.False(by[4].IsCritical);         // inactive
        Assert.True(by[5].IsCritical);          // never stocked counts as 0
        Assert.Equal(4m, by[1].TotalQuantity);
        Assert.Equal(0m, by[5].TotalQuantity);
    }

    [Fact]
    public async Task A_tenant_user_is_always_scoped_to_their_own_company_but_a_super_admin_keeps_the_requested_one()
    {
        _items.GetAllAsync(Arg.Any<GetAllStockItemsRequest>(), Arg.Any<CancellationToken>()).Returns(new List<Item>());
        _items.GetStockQuantitiesAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, decimal>());

        await All().Handle(new GetAllStockItemsQuery(new GetAllStockItemsRequest { CompanyId = 9 }), default);
        await _items.Received(1).GetAllAsync(Arg.Is<GetAllStockItemsRequest>(q => q.CompanyId == 1), Arg.Any<CancellationToken>());

        _user.IsSuperAdmin.Returns(true);
        await All().Handle(new GetAllStockItemsQuery(new GetAllStockItemsRequest { CompanyId = 9 }), default);
        await _items.Received(1).GetAllAsync(Arg.Is<GetAllStockItemsRequest>(q => q.CompanyId == 9), Arg.Any<CancellationToken>());
    }

    private GetStockItemByIdQueryHandler ById() => new(_items, _user, _mapper, NullLogger<GetStockItemByIdQueryHandler>.Instance);

    [Fact]
    public async Task One_item_is_returned_to_its_company_and_hidden_from_others_unless_super_admin()
    {
        _items.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Stock(1, companyId: 1));
        _items.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Stock(2, companyId: 2));

        Assert.True((await ById().Handle(new GetStockItemByIdQuery(1), default)).Success);
        Assert.False((await ById().Handle(new GetStockItemByIdQuery(2), default)).Success);   // another company
        Assert.False((await ById().Handle(new GetStockItemByIdQuery(99), default)).Success);  // missing

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await ById().Handle(new GetStockItemByIdQuery(2), default)).Success);
    }

    private GetStockItemsByCompanyIdQueryHandler ByCompany() => new(_items, _user, _mapper, NullLogger<GetStockItemsByCompanyIdQueryHandler>.Instance);

    [Fact]
    public async Task Items_by_company_use_the_callers_company_unless_super_admin_names_one()
    {
        _items.GetByCompanyIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(c => new List<Item> { Stock(1, companyId: c.Arg<int>()) });

        var own = await ByCompany().Handle(new GetStockItemsByCompanyIdQuery(7), default);
        Assert.Equal(1, own.Data!.Single().CompanyId);

        _user.IsSuperAdmin.Returns(true);
        var other = await ByCompany().Handle(new GetStockItemsByCompanyIdQuery(7), default);
        Assert.Equal(7, other.Data!.Single().CompanyId);
    }

    [Fact]
    public async Task The_cards_are_counted_for_the_callers_company()
    {
        var cards = new StockItemCards(10, 8, 2, 4);
        _items.GetCardsAsync(1, Arg.Any<CancellationToken>()).Returns(cards);

        var r = await new GetStockItemCardsQueryHandler(_items, _user).Handle(new GetStockItemCardsQuery(), default);

        Assert.Equal(cards, r);
    }

    private LookupStockItemBarcodeQueryHandler Lookup() => new(_catalog, _user);

    [Fact]
    public async Task An_unknown_barcode_gives_an_empty_not_found_answer()
    {
        _catalog.LookupAsync(1, "000", Arg.Any<CancellationToken>()).Returns((BarcodeInfo?)null);

        var r = await Lookup().Handle(new LookupStockItemBarcodeQuery("000"), default);

        Assert.False(r.Found);
        Assert.Null(r.Name);
    }

    [Fact]
    public async Task A_known_barcode_fills_the_form_and_a_super_admin_looks_inside_the_chosen_company()
    {
        _catalog.LookupAsync(Arg.Any<int>(), "123", Arg.Any<CancellationToken>())
            .Returns(c => new BarcodeInfo("Own", "Flour", 1, 2, c.Arg<int>() == 5, c.Arg<int>() == 5 ? 42 : null));

        var own = await Lookup().Handle(new LookupStockItemBarcodeQuery("123", CompanyId: 5), default);   // tenant user: company 5 request is ignored
        Assert.True(own.Found);
        Assert.Equal("Flour", own.Name);
        Assert.False(own.ExistsInCompany);

        _user.IsSuperAdmin.Returns(true);
        var chosen = await Lookup().Handle(new LookupStockItemBarcodeQuery("123", CompanyId: 5), default);
        Assert.True(chosen.ExistsInCompany);
        Assert.Equal(42, chosen.ExistingStockItemId);

        var noCompany = await Lookup().Handle(new LookupStockItemBarcodeQuery("123", CompanyId: 0), default);   // falls back to their own
        Assert.False(noCompany.ExistsInCompany);
    }
}
