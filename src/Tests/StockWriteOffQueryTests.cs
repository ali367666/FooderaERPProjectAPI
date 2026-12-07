using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.StockWriteOffs.Queries.GetStockWriteOffs;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class StockWriteOffQueryTests
{
    private readonly IStockWriteOffRepository _repo = Substitute.For<IStockWriteOffRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StockWriteOffQueryTests()
    {
        _user.CompanyId.Returns(4);
        _repo.GetUserNamesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, string> { [9] = "Əli" });
    }

    private static StockWriteOff Row(int id, StockWriteOffReason reason, decimal qty, decimal cost, int? by = 9) => new()
    {
        Id = id, Reason = reason, Quantity = qty, UnitCostAzn = cost, CreatedByUserId = by,
        Warehouse = new Warehouse { Name = "Anbar" }, StockItem = new StockItem { Name = "Un", Unit = UnitOfMeasure.Kg }
    };

    private void Rows(params StockWriteOff[] rows) =>
        _repo.SearchAsync(Arg.Any<int>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(rows.ToList());

    [Fact]
    public async Task No_write_offs_give_an_empty_list_with_zero_loss()
    {
        Rows();
        var result = await new GetStockWriteOffsQueryHandler(_repo, _user).Handle(new GetStockWriteOffsQuery(null, null, null), default);
        Assert.Empty(result.Items);
        Assert.Empty(result.ByReason);
        Assert.Equal(0m, result.TotalLossAzn);
    }

    [Fact]
    public async Task The_loss_is_rounded_per_row_and_totalled_by_reason_in_reason_order()
    {
        Rows(
            Row(1, StockWriteOffReason.Spoiled, 1.5m, 1.115m),   // 1.6725 -> 1.67
            Row(2, StockWriteOffReason.Waste, 2m, 3m),           // 6
            Row(3, StockWriteOffReason.Spoiled, 1m, 0.005m));    // 0.005 -> 0.01 (away from zero)

        var result = await new GetStockWriteOffsQueryHandler(_repo, _user).Handle(new GetStockWriteOffsQuery(null, null, null), default);

        Assert.Equal(new[] { 1.67m, 6m, 0.01m }, result.Items.Select(i => i.LossAzn));
        Assert.Equal(7.68m, result.TotalLossAzn);
        Assert.Equal(new[] { "Waste", "Spoiled" }, result.ByReason.Select(r => r.ReasonName));
        var spoiled = result.ByReason.Single(r => r.Reason == StockWriteOffReason.Spoiled);
        Assert.Equal((2, 1.68m), (spoiled.Count, spoiled.LossAzn));
    }

    [Fact]
    public async Task A_row_shows_who_wrote_it_off_and_survives_missing_navigation_data()
    {
        Rows(Row(1, StockWriteOffReason.Broken, 1, 1), new StockWriteOff { Id = 2, Reason = StockWriteOffReason.Waste, Quantity = 1, UnitCostAzn = 1, CreatedByUserId = 77 });

        var result = await new GetStockWriteOffsQueryHandler(_repo, _user).Handle(new GetStockWriteOffsQuery(null, null, null), default);

        var known = result.Items[0];
        Assert.Equal(("Əli", "Anbar", "Un"), (known.WrittenOffByUserName, known.WarehouseName, known.StockItemName));
        var bare = result.Items[1];
        Assert.Null(bare.WrittenOffByUserName);          // unknown user id
        Assert.Equal(string.Empty, bare.WarehouseName);
        Assert.Equal(string.Empty, bare.StockItemName);
        Assert.Equal(string.Empty, bare.UnitName);
    }

    [Fact]
    public async Task The_search_is_scoped_to_the_callers_company_with_the_business_day_window()
    {
        Rows();
        var from = new DateTime(2026, 5, 1);
        var to = new DateTime(2026, 5, 2);

        await new GetStockWriteOffsQueryHandler(_repo, _user).Handle(new GetStockWriteOffsQuery(from, to, 3), default);

        await _repo.Received(1).SearchAsync(4, ReportPeriodResolver.StoreFromUtc(from), ReportPeriodResolver.StoreToUtc(to), 3, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_a_period_no_bounds_are_passed()
    {
        Rows();
        await new GetStockWriteOffsQueryHandler(_repo, _user).Handle(new GetStockWriteOffsQuery(null, null, null), default);
        await _repo.Received(1).SearchAsync(4, null, null, null, Arg.Any<CancellationToken>());
    }
}
