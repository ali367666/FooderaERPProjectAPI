using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Stock.Commands.UpdateStoreSettings;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Company-level store rules: validation and saving (EF InMemory, real handler).</summary>
public class StoreSettingsTests
{
    private readonly AppDbContext _db;
    private readonly UpdateStoreSettingsCommandHandler _handler;

    public StoreSettingsTests()
    {
        _db = new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        _handler = new UpdateStoreSettingsCommandHandler(new StoreRepository(_db), user);
    }

    private static StoreSettingsResponse Valid() => new()
    {
        AllowNegativeStock = true, MaxDiscountPercent = 15m, BonusEarnPercent = 3m, BonusMaxPaymentPercent = 40m, BonusExpiryDays = 90,
        FiscalEnabled = true, ReceiptWidthMm = 58, ReceiptHeader = "  Hello  ", ReceiptFooter = "  ", AllowReceiptlessSale = true,
        QuickSlotCount = 100, QuickSlotPageSize = 25,
    };

    private Task<StoreSettingsResponse> Save(Action<StoreSettingsResponse>? tweak = null)
    {
        var r = Valid();
        tweak?.Invoke(r);
        return _handler.Handle(new UpdateStoreSettingsCommand(r), default);
    }

    [Fact]
    public async Task Valid_settings_are_saved_trimmed_and_returned()
    {
        var r = await Save();

        var row = _db.StoreSettings.AsNoTracking().Single(s => s.CompanyId == 1);
        Assert.Equal((true, 15m, 3m, 40m, 90, true, 58), (row.AllowNegativeStock, row.MaxDiscountPercent, row.BonusEarnPercent, row.BonusMaxPaymentPercent, row.BonusExpiryDays, row.FiscalEnabled, row.ReceiptWidthMm));
        Assert.Equal(("Hello", null, true, 100, 25), (row.ReceiptHeader, row.ReceiptFooter, row.AllowReceiptlessSale, row.QuickSlotCount, row.QuickSlotPageSize));
        Assert.Equal((15m, "Hello", 25), (r.MaxDiscountPercent, r.ReceiptHeader, r.QuickSlotPageSize));
    }

    [Fact]
    public async Task Saving_twice_updates_the_one_row_of_the_company()
    {
        await Save();
        await Save(x => x.MaxDiscountPercent = 5m);

        Assert.Equal(5m, _db.StoreSettings.AsNoTracking().Single(s => s.CompanyId == 1).MaxDiscountPercent);
    }

    [Theory]
    [InlineData("discountLow")]
    [InlineData("discountHigh")]
    [InlineData("earnHigh")]
    [InlineData("maxPayNegative")]
    [InlineData("expiryNegative")]
    [InlineData("width")]
    [InlineData("slotsZero")]
    [InlineData("slotsHuge")]
    [InlineData("pageZero")]
    [InlineData("pageHuge")]
    public async Task Out_of_range_values_are_refused_and_nothing_is_saved(string problem)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Save(x =>
        {
            switch (problem)
            {
                case "discountLow": x.MaxDiscountPercent = -1; break;
                case "discountHigh": x.MaxDiscountPercent = 100.5m; break;
                case "earnHigh": x.BonusEarnPercent = 101; break;
                case "maxPayNegative": x.BonusMaxPaymentPercent = -5; break;
                case "expiryNegative": x.BonusExpiryDays = -1; break;
                case "width": x.ReceiptWidthMm = 70; break;
                case "slotsZero": x.QuickSlotCount = 0; break;
                case "slotsHuge": x.QuickSlotCount = 10001; break;
                case "pageZero": x.QuickSlotPageSize = 0; break;
                case "pageHuge": x.QuickSlotPageSize = 501; break;
            }
        }));

        // Defaults of a fresh company, none of the sent values.
        var row = _db.StoreSettings.AsNoTracking().SingleOrDefault(s => s.CompanyId == 1);
        Assert.True(row is null || (row.MaxDiscountPercent == 10m && !row.FiscalEnabled && row.QuickSlotCount == 50));
    }

    [Theory]
    [InlineData(58)]
    [InlineData(80)]
    public async Task Both_receipt_widths_are_accepted(int width)
    {
        Assert.Equal(width, (await Save(x => x.ReceiptWidthMm = width)).ReceiptWidthMm);
    }

    [Fact]
    public async Task The_limits_themselves_are_accepted()
    {
        var r = await Save(x => { x.MaxDiscountPercent = 0; x.BonusEarnPercent = 100; x.QuickSlotCount = 10000; x.QuickSlotPageSize = 500; x.BonusExpiryDays = 0; });

        Assert.Equal((0m, 100m, 10000, 500, 0), (r.MaxDiscountPercent, r.BonusEarnPercent, r.QuickSlotCount, r.QuickSlotPageSize, r.BonusExpiryDays));
    }
}
