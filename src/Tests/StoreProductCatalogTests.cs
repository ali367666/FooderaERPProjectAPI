using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Catalog.Commands.SaveStoreProduct;
using Application.StoreMode.Catalog.Commands.SetStoreProductsBonus;
using Application.StoreMode.Catalog.Dtos.Request;
using Application.StoreMode.Catalog.Queries.FindStoreProductByCode;
using Application.StoreMode.Catalog.Queries.GetStoreProduct;
using Application.StoreMode.Catalog.Queries.SearchStoreProducts;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Pricing;
using Application.StoreMode.Pricing.Commands.SaveStoreBranchPrices;
using Application.StoreMode.Pricing.Dtos.Request;
using Application.StoreMode.Pricing.Dtos.Response;
using Application.StoreMode.Pricing.Queries.GetStoreBranchPrices;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Store products: saving with codes and price history, the POS scan, the search, bulk bonus and the per-branch price list.</summary>
public class StoreProductCatalogTests
{
    private const int Company = 1;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreTradeRepository _trade;
    private readonly StorePricingRepository _pricingRepo;
    private readonly StorePricingService _pricing;

    public StoreProductCatalogTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _trade = new StoreTradeRepository(_db);
        _pricingRepo = new StorePricingRepository(_db);
        _pricing = new StorePricingService(_pricingRepo, new StoreAccessRepository(_db), _user);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Restaurants.Add(new Restaurant { Id = 3, CompanyId = 2, Name = "Başqa" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "Mərkəz anbarı" });
        _db.StoreCategories.Add(new StoreCategory { Id = 1, CompanyId = Company, Name = "Süd" });
        _db.StoreCategories.Add(new StoreCategory { Id = 2, CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();
    }

    private SaveStoreProductCommandHandler Save() => new(_store, _trade, _user);

    private static SaveStoreProductRequest Req(string name = "Süd", decimal sale = 2m, decimal purchase = 1m, params string[] codes)
        => new() { Name = name, SalePrice = sale, PurchasePrice = purchase, Barcodes = codes.ToList() };

    private async Task<int> NewProduct(string name = "Süd", decimal sale = 2m, params string[] codes)
        => (await Save().Handle(new SaveStoreProductCommand(null, Req(name, sale, 1m, codes)), default)).Id;

    // ---- saving ----

    [Fact]
    public async Task A_new_product_is_saved_trimmed_rounded_with_its_cost_and_first_price_history()
    {
        var request = Req("  Süd 1L ", 2.005m, 1.234m, "111", " 222 ");
        request.Sku = "  SKU-1 "; request.Brand = " Sütçü "; request.ImageUrl = "  ";

        var saved = await Save().Handle(new SaveStoreProductCommand(null, request), default);

        Assert.Equal(("Süd 1L", "SKU-1", "Sütçü", null), (saved.Name, saved.Sku, saved.Brand, saved.ImageUrl));
        Assert.Equal((2.01m, 1.23m), (saved.SalePrice, saved.PurchasePrice));
        Assert.Equal(1.23m, saved.AverageCost);                          // no stock history: costs what it was bought for
        Assert.Equal(new[] { "111", "222" }, saved.Barcodes.ToArray());
        Assert.Equal("111", saved.PrimaryBarcode);
        var history = _db.StorePriceHistories.ToList();
        Assert.Equal(2, history.Count);                                  // sale and purchase; no wholesale price
        Assert.All(history, h => Assert.Null(h.OldPrice));
    }

    [Fact]
    public async Task Changing_a_price_records_old_and_new_and_an_unchanged_price_records_nothing()
    {
        var id = await NewProduct("Süd", 2m);
        _db.StorePriceHistories.RemoveRange(_db.StorePriceHistories);
        _db.SaveChanges();

        await Save().Handle(new SaveStoreProductCommand(id, Req("Süd", 2.5m, 1m)), default);

        var change = Assert.Single(_db.StorePriceHistories);
        Assert.Equal((StorePriceType.Sale, 2m, 2.5m, 7), (change.PriceType, change.OldPrice, change.NewPrice, change.CreatedByUserId));
    }

    [Theory]
    [InlineData("", 1, 1, 0, 0)]       // no name
    [InlineData("A", -1, 1, 0, 0)]     // negative sale price
    [InlineData("A", 1, -1, 0, 0)]     // negative purchase price
    [InlineData("A", 1, 1, 101, 0)]    // VAT over 100
    [InlineData("A", 1, 1, -1, 0)]     // negative VAT
    [InlineData("A", 1, 1, 0, -1)]     // negative minimum stock
    public async Task Invalid_numbers_and_a_missing_name_are_refused(string name, decimal sale, decimal purchase, decimal vat, decimal minimum)
    {
        var request = Req(name, sale, purchase);
        request.VatPercent = vat; request.MinimumStock = minimum;

        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, request), default));
        Assert.Empty(_db.StoreProducts);
    }

    [Fact]
    public async Task An_unknown_unit_a_foreign_category_and_a_repeated_barcode_in_the_request_are_refused()
    {
        var badUnit = Req(); badUnit.Unit = (UnitOfMeasure)999;
        var foreign = Req(); foreign.CategoryId = 2;
        var twice = Req(codes: new[] { "111", " 111 " });

        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, badUnit), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, foreign), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, twice), default));
        Assert.Empty(_db.StoreProducts);
    }

    [Fact]
    public async Task A_barcode_or_sku_used_by_another_product_is_refused_but_the_product_may_keep_its_own()
    {
        var first = Req("A", codes: new[] { "111" }); first.Sku = "Sku-A";
        var id = (await Save().Handle(new SaveStoreProductCommand(null, first), default)).Id;

        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, Req("B", codes: new[] { "111" })), default));
        var sameSku = Req("B"); sameSku.Sku = "SKU-a";
        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, sameSku), default));   // any case

        var again = Req("A2", codes: new[] { "111" }); again.Sku = "Sku-A";
        Assert.Equal("A2", (await Save().Handle(new SaveStoreProductCommand(id, again), default)).Name);
    }

    [Fact]
    public async Task Another_companys_barcode_does_not_block_this_one()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 50, CompanyId = 2, Name = "Başqa", Unit = UnitOfMeasure.Piece });
        _db.StoreProductBarcodes.Add(new StoreProductBarcode { CompanyId = 2, StoreProductId = 50, Barcode = "111" });
        _db.SaveChanges();

        var saved = await Save().Handle(new SaveStoreProductCommand(null, Req("A", codes: new[] { "111" })), default);

        Assert.Equal("111", saved.PrimaryBarcode);
    }

    [Fact]
    public async Task Editing_replaces_the_barcode_list_and_the_first_one_becomes_primary()
    {
        var id = await NewProduct("A", 2m, "111", "222");

        var saved = await Save().Handle(new SaveStoreProductCommand(id, Req("A", 2m, 1m, "333", "222")), default);

        Assert.Equal(new[] { "222", "333" }, saved.Barcodes.OrderBy(b => b).ToArray());
        Assert.Equal("333", saved.PrimaryBarcode);
        Assert.Equal(2, _db.StoreProductBarcodes.Count());
    }

    [Fact]
    public async Task A_foreign_or_missing_product_cannot_be_edited()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 50, CompanyId = 2, Name = "Başqa", Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();

        await Assert.ThrowsAsync<NotFoundException>(() => Save().Handle(new SaveStoreProductCommand(50, Req()), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Save().Handle(new SaveStoreProductCommand(999, Req()), default));
    }

    [Fact]
    public async Task Serial_tracking_cannot_be_switched_while_there_is_stock_but_can_when_the_stock_is_zero()
    {
        var id = await NewProduct();
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = id, Quantity = 4 });
        _db.SaveChanges();
        var tracked = Req(); tracked.TracksSerial = true;

        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(id, tracked), default));

        _db.StoreStockBalances.Single().Quantity = 0;
        _db.SaveChanges();
        Assert.True((await Save().Handle(new SaveStoreProductCommand(id, tracked), default)).TracksSerial);
    }

    [Fact]
    public async Task The_campaign_needs_a_price_a_sane_period_and_without_a_price_the_period_is_dropped()
    {
        var negative = Req(); negative.CampaignPrice = -1m;
        var backwards = Req(); backwards.CampaignPrice = 1m; backwards.CampaignFromUtc = new DateTime(2026, 12, 10); backwards.CampaignToUtc = new DateTime(2026, 12, 1);
        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, negative), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Save().Handle(new SaveStoreProductCommand(null, backwards), default));

        var noPrice = Req(); noPrice.CampaignFromUtc = new DateTime(2026, 12, 1); noPrice.CampaignToUtc = new DateTime(2026, 12, 10);
        var saved = await Save().Handle(new SaveStoreProductCommand(null, noPrice), default);

        Assert.Equal((null, null, null), (saved.CampaignPrice, saved.CampaignFromUtc, saved.CampaignToUtc));
    }

    // ---- reading ----

    private GetStoreProductQueryHandler Get() => new(_store, _user, _pricing);

    [Fact]
    public async Task One_product_carries_its_effective_price_the_branch_price_and_a_running_campaign()
    {
        var id = await NewProduct("Süd", 2m);
        _db.StoreBranchPrices.Add(new StoreBranchPrice { CompanyId = Company, StoreProductId = id, RestaurantId = 1, SalePrice = 1.8m });
        _db.SaveChanges();

        Assert.Equal(2m, (await Get().Handle(new GetStoreProductQuery(id), default)).EffectivePrice);
        Assert.Equal(1.8m, (await Get().Handle(new GetStoreProductQuery(id, WarehouseId: 1), default)).EffectivePrice);

        var campaign = Req("Süd", 2m); campaign.CampaignPrice = 1.5m;
        await Save().Handle(new SaveStoreProductCommand(id, campaign), default);
        Assert.Equal(1.5m, (await Get().Handle(new GetStoreProductQuery(id, WarehouseId: 1), default)).EffectivePrice);   // the campaign beats the branch price
    }

    [Fact]
    public async Task A_foreign_or_missing_product_is_not_found()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 50, CompanyId = 2, Name = "Başqa", Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();

        await Assert.ThrowsAsync<NotFoundException>(() => Get().Handle(new GetStoreProductQuery(50), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Get().Handle(new GetStoreProductQuery(999), default));
    }

    // ---- scan ----

    private FindStoreProductByCodeQueryHandler Find() => new(_store, _user, _pricing);

    [Fact]
    public async Task A_scan_finds_the_product_by_barcode_or_sku_with_the_stock_of_the_warehouse()
    {
        var request = Req("Süd", 2m, 1m, "4780001");
        request.Sku = "MILK";
        var id = (await Save().Handle(new SaveStoreProductCommand(null, request), default)).Id;
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = id, Quantity = 6 });
        _db.SaveChanges();

        var byBarcode = await Find().Handle(new FindStoreProductByCodeQuery(" 4780001 ", 1), default);
        var bySku = await Find().Handle(new FindStoreProductByCodeQuery("milk", null), default);

        Assert.Equal((id, 6m, null), (byBarcode.Id, byBarcode.Stock, byBarcode.ScannedQuantity));
        Assert.Equal(id, bySku.Id);
        Assert.Null(bySku.Stock);
    }

    [Fact]
    public async Task A_blank_unknown_or_inactive_code_finds_nothing_and_another_companys_code_is_invisible()
    {
        var inactive = Req("Köhnə", 2m, 1m, "555"); inactive.IsActive = false;
        await Save().Handle(new SaveStoreProductCommand(null, inactive), default);
        _db.StoreProducts.Add(new StoreProduct { Id = 50, CompanyId = 2, Name = "Başqa", Unit = UnitOfMeasure.Piece });
        _db.StoreProductBarcodes.Add(new StoreProductBarcode { CompanyId = 2, StoreProductId = 50, Barcode = "777" });
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Find().Handle(new FindStoreProductByCodeQuery("  ", null), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Find().Handle(new FindStoreProductByCodeQuery("000", null), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Find().Handle(new FindStoreProductByCodeQuery("555", null), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Find().Handle(new FindStoreProductByCodeQuery("777", null), default));
    }

    [Theory]
    [InlineData(UnitOfMeasure.Kg, "2000120125007", 1.25)]       // item 00012, 1250 g, 2 check digits
    [InlineData(UnitOfMeasure.Liter, "2000120050007", 0.5)]     // 500 ml
    [InlineData(UnitOfMeasure.Piece, "2000120003007", 30)]      // pieces are not divided
    public async Task A_weighed_goods_label_finds_the_item_and_carries_the_quantity_on_it(UnitOfMeasure unit, string label, double expected)
    {
        var request = Req("Pendir", 10m, 5m, "12");        // the item code without its leading zeros
        request.Unit = unit;
        await Save().Handle(new SaveStoreProductCommand(null, request), default);

        var found = await Find().Handle(new FindStoreProductByCodeQuery(label, null), default);

        Assert.Equal("Pendir", found.Name);
        Assert.Equal((decimal)expected, found.ScannedQuantity);
    }

    // ---- search ----

    private SearchStoreProductsQueryHandler Search() => new(_store, _trade, _user, _pricing);

    private async Task SeedCatalog()
    {
        var a = Req("Süd 1L", 2m, 1m, "111"); a.CategoryId = 1; a.Sku = "MILK-1";
        var b = Req("Çörək", 0.8m, 0.4m, "222");
        var c = Req("Köhnə süd", 1m, 1m); c.CategoryId = 1; c.IsActive = false;
        foreach (var r in new[] { a, b, c })
            await Save().Handle(new SaveStoreProductCommand(null, r), default);
        _db.StoreProducts.Add(new StoreProduct { Id = 50, CompanyId = 2, Name = "Süd başqa", Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();
    }

    [Fact]
    public async Task The_search_matches_name_sku_or_barcode_in_any_case_inside_the_company_ordered_by_name()
    {
        await SeedCatalog();

        Assert.Equal(new[] { "Köhnə süd", "Süd 1L" }, (await Search().Handle(new SearchStoreProductsQuery("SÜD", null, null, 1, 50, null), default)).Items.Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "Süd 1L" }, (await Search().Handle(new SearchStoreProductsQuery("milk", null, null, 1, 50, null), default)).Items.Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "Çörək" }, (await Search().Handle(new SearchStoreProductsQuery("222", null, null, 1, 50, null), default)).Items.Select(p => p.Name).ToArray());
        Assert.Equal(3, (await Search().Handle(new SearchStoreProductsQuery(null, null, null, 1, 50, null), default)).Total);
    }

    [Fact]
    public async Task The_product_list_can_put_the_last_added_product_first_across_pages()
    {
        await SeedCatalog();
        var newest = _db.StoreProducts.Where(p => p.CompanyId == 1).OrderByDescending(p => p.Id).Select(p => p.Id).ToArray();

        var first = await Search().Handle(new SearchStoreProductsQuery(null, null, null, 1, 2, null, true), default);
        var second = await Search().Handle(new SearchStoreProductsQuery(null, null, null, 2, 2, null, true), default);

        Assert.Equal(newest, first.Items.Concat(second.Items).Select(p => p.Id).ToArray());
    }

    [Fact]
    public async Task The_search_filters_by_category_and_active_flag_and_pages_with_a_clamped_size()
    {
        await SeedCatalog();

        var inCategory = await Search().Handle(new SearchStoreProductsQuery(null, 1, true, 1, 50, null), default);
        var paged = await Search().Handle(new SearchStoreProductsQuery(null, null, null, 2, 2, null), default);
        var clamped = await Search().Handle(new SearchStoreProductsQuery(null, null, null, 0, 0, null), default);

        Assert.Equal(new[] { "Süd 1L" }, inCategory.Items.Select(p => p.Name).ToArray());
        Assert.Equal((3, 1), (paged.Total, paged.Items.Count));
        Assert.Equal((3, 1), (clamped.Total, clamped.Items.Count));       // page 0 → 1, size 0 → 1
    }

    [Fact]
    public async Task The_search_with_a_warehouse_carries_the_stock_the_effective_price_and_the_last_supplier()
    {
        await SeedCatalog();
        var milk = _db.StoreProducts.Single(p => p.Name == "Süd 1L");
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = 1, StoreProductId = milk.Id, Quantity = 9 });
        _db.StoreBranchPrices.Add(new StoreBranchPrice { CompanyId = Company, StoreProductId = milk.Id, RestaurantId = 1, SalePrice = 1.7m });
        _db.SaveChanges();

        var item = (await Search().Handle(new SearchStoreProductsQuery("Süd 1L", null, null, 1, 10, 1), default)).Items.Single();

        Assert.Equal((9m, 1.7m), (item.Stock, item.EffectivePrice));
        Assert.Null((await Search().Handle(new SearchStoreProductsQuery("Süd 1L", null, null, 1, 10, null), default)).Items.Single().Stock);
    }

    // ---- bulk bonus ----

    private SetStoreProductsBonusCommandHandler Bonus() => new(_store, _user);

    [Fact]
    public async Task Bonus_is_switched_for_the_listed_products_of_the_company_only()
    {
        await SeedCatalog();
        var ids = _db.StoreProducts.Where(p => p.CompanyId == Company).Select(p => p.Id).Take(2).ToList();
        ids.Add(50);                                                       // another company's product

        var result = await Bonus().Handle(new SetStoreProductsBonusCommand(new SetStoreProductsBonusRequest { ProductIds = ids, EarnsBonus = false }), default);

        Assert.Equal(2, result.Changed);
        Assert.True(_db.StoreProducts.Single(p => p.Id == 50).EarnsBonus);
    }

    [Fact]
    public async Task Bonus_by_a_search_or_category_covers_everything_the_list_shows()
    {
        await SeedCatalog();

        var bySearch = await Bonus().Handle(new SetStoreProductsBonusCommand(new SetStoreProductsBonusRequest { Term = "süd", EarnsBonus = false }), default);
        var byCategory = await Bonus().Handle(new SetStoreProductsBonusCommand(new SetStoreProductsBonusRequest { CategoryId = 1, EarnsBonus = true }), default);

        Assert.Equal(2, bySearch.Changed);                                 // the company's two, not the other company's
        Assert.Equal(2, byCategory.Changed);
        Assert.True(_db.StoreProducts.Single(p => p.Name == "Süd 1L").EarnsBonus);
    }

    [Fact]
    public async Task Bonus_without_a_selection_or_over_the_limit_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus().Handle(new SetStoreProductsBonusCommand(new SetStoreProductsBonusRequest()), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus().Handle(new SetStoreProductsBonusCommand(new SetStoreProductsBonusRequest { ProductIds = new List<int>() }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus().Handle(new SetStoreProductsBonusCommand(
            new SetStoreProductsBonusRequest { ProductIds = Enumerable.Range(1, 5001).ToList() }), default));
    }

    // ---- branch prices ----

    private SaveStoreBranchPricesCommandHandler SavePrices() => new(_pricingRepo, _store, _user);
    private GetStoreBranchPricesQueryHandler GetPrices() => new(_pricingRepo, _user);

    private static SaveStoreBranchPricesRequest Prices(params (int Branch, decimal Price)[] p)
        => new() { Prices = p.Select(x => new StoreBranchPriceItem { BranchId = x.Branch, SalePrice = x.Price }).ToList() };

    [Fact]
    public async Task The_branch_price_list_is_replaced_whole_rounded_and_read_back()
    {
        var id = await NewProduct();

        await SavePrices().Handle(new SaveStoreBranchPricesCommand(id, Prices((1, 1.999m), (2, 2.5m))), default);
        await SavePrices().Handle(new SaveStoreBranchPricesCommand(id, Prices((2, 3m))), default);       // branch 1 dropped, branch 2 changed

        var list = await GetPrices().Handle(new GetStoreBranchPricesQuery(id), default);
        Assert.Equal((2, 3m), (list.Single().BranchId, list.Single().SalePrice));
        await SavePrices().Handle(new SaveStoreBranchPricesCommand(id, Prices((1, 1.999m))), default);
        Assert.Equal(2m, (await GetPrices().Handle(new GetStoreBranchPricesQuery(id), default)).Single().SalePrice);
    }

    [Fact]
    public async Task A_branch_price_needs_a_positive_price_a_branch_of_the_company_and_one_row_per_branch()
    {
        var id = await NewProduct();

        await Assert.ThrowsAsync<BadRequestException>(() => SavePrices().Handle(new SaveStoreBranchPricesCommand(id, Prices((1, 0m))), default));
        await Assert.ThrowsAsync<BadRequestException>(() => SavePrices().Handle(new SaveStoreBranchPricesCommand(id, Prices((3, 1m))), default));          // another company's branch
        await Assert.ThrowsAsync<BadRequestException>(() => SavePrices().Handle(new SaveStoreBranchPricesCommand(id, Prices((1, 1m), (1, 2m))), default));
        await Assert.ThrowsAsync<NotFoundException>(() => SavePrices().Handle(new SaveStoreBranchPricesCommand(999, Prices((1, 1m))), default));
        Assert.Empty(_db.StoreBranchPrices);
    }

    [Fact]
    public async Task Another_companys_branch_prices_are_not_listed()
    {
        _db.StoreBranchPrices.Add(new StoreBranchPrice { CompanyId = 2, StoreProductId = 50, RestaurantId = 3, SalePrice = 9m });
        _db.SaveChanges();

        Assert.Empty(await GetPrices().Handle(new GetStoreBranchPricesQuery(50), default));
    }
}
