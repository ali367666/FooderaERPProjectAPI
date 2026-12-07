using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Extras.Commands.DiscardStoreHeldSale;
using Application.StoreMode.Extras.Commands.HoldStoreSale;
using Application.StoreMode.Extras.Commands.ResumeStoreHeldSale;
using Application.StoreMode.Extras.Commands.SaveStoreQuickSlot;
using Application.StoreMode.Extras.Queries.GetStoreHeldSales;
using Application.StoreMode.Extras.Queries.GetStoreQuickSlots;
using Application.StoreMode.Extras.Queries.GetStoreSerialHistory;
using Application.StoreMode.Extras.Queries.SearchStoreSerials;
using Application.StoreMode.Pricing;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Store till extras on the real repositories: carts put aside, the shared quick buttons and the serial / IMEI lookups.</summary>
public class StoreHeldSalesQuickSlotsSerialsTests
{
    private const int Company = 1, Register = 1, Cashier = 7;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StorePricingService _pricing;

    public StoreHeldSalesQuickSlotsSerialsTests()
    {
        _user.UserId.Returns(Cashier);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _pricing = new StorePricingService(new StorePricingRepository(_db), new StoreAccessRepository(_db), _user);

        _db.Restaurants.Add(new Domain.Entities.Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "Anbar" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 3, CompanyId = 2, RestaurantId = 1, WarehouseId = 1, Name = "Başqa" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = Cashier });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 2, RestaurantId = 1, CashierUserId = 99 });
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = Company, Name = "Süd", SalePrice = 2m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "Çörək", SalePrice = 0.8m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 3, CompanyId = 2, Name = "Başqa", SalePrice = 1m, Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();
    }

    private HoldStoreSaleCommandHandler Hold() => new(_store, _user, _pricing);
    private ResumeStoreHeldSaleCommandHandler Resume() => new(_store, _user, _pricing);
    private DiscardStoreHeldSaleCommandHandler Discard() => new(_store, _user, _pricing);
    private GetStoreHeldSalesQueryHandler Held() => new(_store, _user, _pricing);

    private static HoldStoreSaleRequest Cart(int register = Register, params (int Product, decimal Qty, decimal Discount)[] lines)
    {
        var r = new HoldStoreSaleRequest { StoreCashRegisterId = register, Title = "  Əli  " };
        foreach (var l in lines)
            r.Lines.Add(new HeldCartLine { ProductId = l.Product, Quantity = l.Qty, DiscountAmount = l.Discount });
        return r;
    }

    // ---- held sales ----

    [Fact]
    public async Task A_changed_price_and_the_receipt_discount_come_back_with_the_cart()
    {
        var cart = Cart(Register, (1, 3m, 0m));
        cart.Lines[0].OverridePrice = 1.5m;
        cart.Lines[0].PriceChangeReason = "əzik qutu";
        cart.GeneralDiscount = 10m;
        cart.GeneralDiscountIsPercent = true;

        var held = await Hold().Handle(new HoldStoreSaleCommand(cart), default);
        var taken = await Resume().Handle(new ResumeStoreHeldSaleCommand(held.Id), default);

        Assert.Equal(4.05m, held.Total);                        // 3×1.5 − 10%
        Assert.Equal(1.5m, taken.Lines[0].OverridePrice);
        Assert.Equal("əzik qutu", taken.Lines[0].PriceChangeReason);
        Assert.Equal(10m, taken.GeneralDiscount);
        Assert.True(taken.GeneralDiscountIsPercent);
    }

    [Fact]
    public async Task A_cart_saved_before_discounts_were_kept_still_opens()
    {
        var held = await Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 3m, 0m))), default);
        var row = await _db.StoreHeldSales.SingleAsync();
        row.CartJson = "[{\"ProductId\":1,\"Quantity\":3,\"DiscountAmount\":0}]";
        await _db.SaveChangesAsync();

        var taken = await Resume().Handle(new ResumeStoreHeldSaleCommand(held.Id), default);

        Assert.Equal(3m, Assert.Single(taken.Lines).Quantity);
        Assert.Equal(0m, taken.GeneralDiscount);
    }

    [Fact]
    public async Task A_cart_put_aside_keeps_its_lines_a_trimmed_title_and_the_total_after_discounts()
    {
        var held = await Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 3m, 0.5m), (2, 2m, 0m))), default);

        Assert.Equal("Əli", held.Title);
        Assert.Equal(2, held.ItemCount);
        Assert.Equal(7.1m, held.Total);                         // 3×2 − 0.5 + 2×0.8
        Assert.Equal(Cashier, held.CashierUserId);
        Assert.Equal(new[] { 1, 2 }, held.Lines.Select(l => l.ProductId).ToArray());
        Assert.Single(_db.StoreHeldSales);
    }

    [Fact]
    public async Task A_blank_title_is_stored_as_none()
    {
        var request = Cart(Register, (1, 1m, 0m));
        request.Title = "   ";

        var held = await Hold().Handle(new HoldStoreSaleCommand(request), default);

        Assert.Null(held.Title);
    }

    [Fact]
    public async Task An_empty_cart_a_missing_till_or_a_missing_shift_cannot_be_put_aside()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(Register)), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(99, (1, 1m, 0m))), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(3, (1, 1m, 0m))), default));   // another company's till

        _db.StoreCashShifts.RemoveRange(_db.StoreCashShifts.Where(s => s.StoreCashRegisterId == 1));
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 1m, 0m))), default));
        Assert.Empty(_db.StoreHeldSales);
    }

    [Fact]
    public async Task A_till_with_another_cashiers_open_shift_cannot_be_used_to_put_a_cart_aside()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(2, (1, 1m, 0m))), default));
    }

    [Fact]
    public async Task A_cart_with_an_unknown_product_a_foreign_product_or_a_zero_quantity_is_refused_whole()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 1m, 0m), (99, 1m, 0m))), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (3, 1m, 0m))), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 0m, 0m))), default));
        Assert.Empty(_db.StoreHeldSales);
    }

    [Fact]
    public async Task The_list_of_a_till_shows_only_its_own_held_carts()
    {
        await Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 1m, 0m))), default);
        _db.StoreHeldSales.Add(new StoreHeldSale { CompanyId = Company, StoreCashRegisterId = 2, CashierUserId = 99, CartJson = "[]", ItemCount = 0 });
        _db.SaveChanges();

        var list = await Held().Handle(new GetStoreHeldSalesQuery(Register), default);

        Assert.Single(list);
        Assert.Single(list[0].Lines);
        await Assert.ThrowsAsync<NotFoundException>(() => Held().Handle(new GetStoreHeldSalesQuery(3), default));   // another company's till
        await Assert.ThrowsAsync<NotFoundException>(() => Held().Handle(new GetStoreHeldSalesQuery(99), default));
    }

    [Fact]
    public async Task Taking_a_cart_back_returns_it_and_removes_it_so_it_cannot_be_taken_twice()
    {
        var held = await Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 2m, 0m))), default);

        var resumed = await Resume().Handle(new ResumeStoreHeldSaleCommand(held.Id), default);

        Assert.Equal(held.Id, resumed.Id);
        Assert.Equal(2m, resumed.Lines.Single().Quantity);
        Assert.Empty(_db.StoreHeldSales);
        await Assert.ThrowsAsync<NotFoundException>(() => Resume().Handle(new ResumeStoreHeldSaleCommand(held.Id), default));
    }

    [Fact]
    public async Task Discarding_removes_the_cart_and_a_missing_or_foreign_one_is_not_found()
    {
        var held = await Hold().Handle(new HoldStoreSaleCommand(Cart(Register, (1, 1m, 0m))), default);
        _db.StoreHeldSales.Add(new StoreHeldSale { Id = 50, CompanyId = 2, StoreCashRegisterId = 3, CashierUserId = 1, CartJson = "[]" });
        _db.SaveChanges();

        Assert.True(await Discard().Handle(new DiscardStoreHeldSaleCommand(held.Id), default));

        Assert.Empty(_db.StoreHeldSales.Where(h => h.CompanyId == Company));
        await Assert.ThrowsAsync<NotFoundException>(() => Discard().Handle(new DiscardStoreHeldSaleCommand(held.Id), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Discard().Handle(new DiscardStoreHeldSaleCommand(50), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Resume().Handle(new ResumeStoreHeldSaleCommand(50), default));
        Assert.Single(_db.StoreHeldSales);                      // the other company's cart is untouched
    }

    // ---- quick slots ----

    private SaveStoreQuickSlotCommandHandler SaveSlot() => new(_store, _user, _pricing);
    private GetStoreQuickSlotsQueryHandler Slots() => new(_store, _user, _pricing);

    [Fact]
    public async Task The_quick_buttons_are_as_many_as_the_company_setting_and_start_empty()
    {
        var slots = await Slots().Handle(new GetStoreQuickSlotsQuery(Register), default);

        Assert.Equal(50, slots.Count);
        Assert.Equal(Enumerable.Range(1, 50), slots.Select(s => s.SlotNumber));
        Assert.All(slots, s => Assert.Null(s.ProductId));
    }

    [Fact]
    public async Task A_saved_button_shows_the_product_its_price_and_the_trimmed_label()
    {
        var slots = await SaveSlot().Handle(new SaveStoreQuickSlotCommand(Register,
            new SaveStoreQuickSlotRequest { SlotNumber = 3, ProductId = 1, Label = "  Süd  ", Color = " red " }), default);

        var slot = slots.Single(s => s.ProductId is not null);
        Assert.Equal((3, "Süd", 2m, "Süd", "red"), (slot.SlotNumber, slot.ProductName, slot.SalePrice, slot.Label, slot.Color));
    }

    [Fact]
    public async Task Saving_a_slot_again_replaces_its_product_without_adding_a_second_row()
    {
        await SaveSlot().Handle(new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 1, ProductId = 1 }), default);
        var slots = await SaveSlot().Handle(new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 1, ProductId = 2, Label = " " }), default);

        Assert.Single(_db.StoreQuickSlots);
        Assert.Equal("Çörək", slots[0].ProductName);
        Assert.Null(slots[0].Label);
    }

    [Fact]
    public async Task A_button_without_a_product_empties_the_slot()
    {
        await SaveSlot().Handle(new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 1, ProductId = 1 }), default);

        var slots = await SaveSlot().Handle(new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 1, ProductId = null }), default);

        Assert.Empty(_db.StoreQuickSlots);
        Assert.Null(slots[0].ProductId);
        await SaveSlot().Handle(new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 2, ProductId = null }), default);   // emptying an empty slot is fine
    }

    [Fact]
    public async Task The_buttons_are_shared_by_every_till_of_the_company_and_kept_under_the_first_one()
    {
        await SaveSlot().Handle(new SaveStoreQuickSlotCommand(2, new SaveStoreQuickSlotRequest { SlotNumber = 5, ProductId = 1 }), default);

        Assert.Equal(1, _db.StoreQuickSlots.Single().StoreCashRegisterId);
        Assert.Equal("Süd", (await Slots().Handle(new GetStoreQuickSlotsQuery(Register), default))[4].ProductName);
        Assert.Equal("Süd", (await Slots().Handle(new GetStoreQuickSlotsQuery(2), default))[4].ProductName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task A_button_number_outside_the_range_is_refused(int number)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => SaveSlot().Handle(
            new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = number, ProductId = 1 }), default));
    }

    [Fact]
    public async Task The_company_setting_changes_how_many_buttons_there_are()
    {
        (await _store.GetOrCreateSettingsAsync(Company, default)).QuickSlotCount = 5;
        await _store.SaveChangesAsync(default);

        Assert.Equal(5, (await Slots().Handle(new GetStoreQuickSlotsQuery(Register), default)).Count);
        await Assert.ThrowsAsync<BadRequestException>(() => SaveSlot().Handle(
            new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 6, ProductId = 1 }), default));
    }

    [Fact]
    public async Task A_button_needs_a_real_till_of_the_company_and_a_real_product_of_the_company()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => SaveSlot().Handle(
            new SaveStoreQuickSlotCommand(3, new SaveStoreQuickSlotRequest { SlotNumber = 1, ProductId = 1 }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveSlot().Handle(
            new SaveStoreQuickSlotCommand(Register, new SaveStoreQuickSlotRequest { SlotNumber = 1, ProductId = 3 }), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Slots().Handle(new GetStoreQuickSlotsQuery(99), default));
        Assert.Empty(_db.StoreQuickSlots);
    }

    // ---- serials ----

    private void SeedSerials()
    {
        _db.StoreSerialUnits.Add(new StoreSerialUnit { Id = 1, CompanyId = Company, StoreProductId = 1, SerialNumber = "IMEI-100", WarehouseId = 1, Status = StoreSerialStatus.InStock });
        _db.StoreSerialUnits.Add(new StoreSerialUnit { Id = 2, CompanyId = Company, StoreProductId = 1, SerialNumber = "IMEI-200", WarehouseId = 1, Status = StoreSerialStatus.Sold, SoldAtUtc = new DateTime(2026, 12, 1) });
        _db.StoreSerialUnits.Add(new StoreSerialUnit { Id = 3, CompanyId = Company, StoreProductId = 2, SerialNumber = "SN-300", Status = StoreSerialStatus.InStock });
        _db.StoreSerialUnits.Add(new StoreSerialUnit { Id = 4, CompanyId = 2, StoreProductId = 3, SerialNumber = "IMEI-999", Status = StoreSerialStatus.InStock });
        _db.StoreSerialEvents.Add(new StoreSerialEvent { StoreSerialUnitId = 2, Type = StoreSerialEventType.Sold, CreatedAtUtc = new DateTime(2026, 12, 1), DocumentType = "Sale", DocumentNo = "S-1" });
        _db.StoreSerialEvents.Add(new StoreSerialEvent { StoreSerialUnitId = 2, Type = StoreSerialEventType.Received, CreatedAtUtc = new DateTime(2026, 11, 1), DocumentType = "Purchase", DocumentNo = "P-1", Note = "ilk" });
        _db.SaveChanges();
    }

    private SearchStoreSerialsQueryHandler SerialSearch() => new(_store, _user, _pricing);

    [Fact]
    public async Task The_serial_search_filters_by_text_product_warehouse_and_status_inside_the_company()
    {
        SeedSerials();

        Assert.Equal(new[] { "IMEI-100", "IMEI-200", "SN-300" }, (await SerialSearch().Handle(new SearchStoreSerialsQuery(null, null, null, null), default)).Select(u => u.SerialNumber).ToArray());
        Assert.Equal(new[] { "IMEI-100", "IMEI-200" }, (await SerialSearch().Handle(new SearchStoreSerialsQuery(" imei ", null, null, null), default)).Select(u => u.SerialNumber).ToArray());   // trimmed, any case
        Assert.Equal(new[] { "SN-300" }, (await SerialSearch().Handle(new SearchStoreSerialsQuery(null, 2, null, null), default)).Select(u => u.SerialNumber).ToArray());
        Assert.Equal(new[] { "IMEI-200" }, (await SerialSearch().Handle(new SearchStoreSerialsQuery(null, null, null, StoreSerialStatus.Sold), default)).Select(u => u.SerialNumber).ToArray());
        Assert.Equal(2, (await SerialSearch().Handle(new SearchStoreSerialsQuery(null, null, 1, null), default)).Count);
    }

    [Fact]
    public async Task The_serial_search_never_shows_another_companys_units_and_carries_the_product_and_warehouse_names()
    {
        SeedSerials();

        var all = await SerialSearch().Handle(new SearchStoreSerialsQuery("IMEI-999", null, null, null), default);
        var one = (await SerialSearch().Handle(new SearchStoreSerialsQuery("IMEI-100", null, null, null), default)).Single();

        Assert.Empty(all);
        Assert.Equal(("Süd", "Anbar", StoreSerialStatus.InStock), (one.ProductName, one.WarehouseName, one.Status));
        Assert.Empty(one.History);                              // the list does not carry the history
    }

    [Fact]
    public async Task The_history_of_a_serial_lists_its_events_oldest_first_and_a_foreign_unit_is_not_found()
    {
        SeedSerials();
        var handler = new GetStoreSerialHistoryQueryHandler(_store, _user, _pricing);

        var unit = await handler.Handle(new GetStoreSerialHistoryQuery(2), default);

        Assert.Equal(new[] { StoreSerialEventType.Received, StoreSerialEventType.Sold }, unit.History.Select(e => e.Type).ToArray());
        Assert.Equal(("P-1", "ilk"), (unit.History[0].DocumentNo, unit.History[0].Note));
        Assert.Equal(new DateTime(2026, 12, 1), unit.SoldAtUtc);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetStoreSerialHistoryQuery(4), default));
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetStoreSerialHistoryQuery(99), default));
    }
}
