using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.StockAssets.Commands.CreateStockAssetIncrease;
using Application.StockAssets.Dtos.Request;
using Application.StockAssets.Queries.GetStockAssetHistory;
using Application.StockAssets.Queries.GetStockAssets;
using Application.StockRequests.Dtos.Response;
using Application.StockRequests.Queries;
using Application.StockRequests.Queries.GetAll;
using Application.StockRequests.Queries.GetById;
using Application.StockRequests.Queries.GetStockRequestCards;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.EntityFrameworkCore.Storage;
using NSubstitute;
using Xunit;
using Item = Domain.Entities.WarehouseAndStock.StockItem;
using Request = Domain.Entities.WarehouseAndStock.StockRequest;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

public class StockRequestQueriesAndStockAssetsTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StockRequestQueriesAndStockAssetsTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
    }

    // ---- stock requests ----

    private readonly IStockRequestRepository _requests = Substitute.For<IStockRequestRepository>();

    private static Request Req(int id, int companyId = 1, WarehouseType supplier = WarehouseType.HeadOffice) => new()
    {
        Id = id, CompanyId = companyId, RequestingWarehouseId = 1, SupplyingWarehouseId = 2, Status = StockRequestStatus.Submitted, Note = "n",
        RequestingWarehouse = new Warehouse { Id = 1, Name = "Kitchen" }, SupplyingWarehouse = new Warehouse { Id = 2, Name = "Main", Type = supplier },
        RequestedByUser = new User { FullName = "Ali Aliyev" },
        Lines = new List<StockRequestLine> { new() { Id = 1, StockItemId = 9, Quantity = 3m, StockItem = new Item { Id = 9, Name = "Flour" } } },
    };

    [Fact]
    public async Task Stock_requests_are_numbered_typed_and_listed_with_their_lines()
    {
        _requests.GetAllWithDetailsAsync(Arg.Any<CancellationToken>()).Returns(new List<Request> { Req(7), Req(8, supplier: WarehouseType.Restaurant) });

        var r = await new GetAllStockRequestsQueryHandler(_requests, _user).Handle(new GetAllStockRequestsQuery(), default);

        var first = r.Data![0];
        Assert.Equal(("SR-000007", "Supply", "Kitchen", "Main", "Ali Aliyev", 1), (first.DocumentNo, first.RequestType, first.RequestingWarehouseName, first.SupplyingWarehouseName, first.RequestedByUserName, first.LineCount));
        Assert.Equal(("Flour", 3m), (first.Lines.Single().StockItemName, first.Lines.Single().Quantity));
        Assert.Equal("Transfer", r.Data[1].RequestType);       // from another branch rather than head office
    }

    [Fact]
    public async Task A_tenant_sees_only_their_requests_and_a_super_admin_one_company_or_all()
    {
        _requests.GetAllWithDetailsAsync(Arg.Any<CancellationToken>()).Returns(new List<Request> { Req(1), Req(2, companyId: 2), Req(3, companyId: 2) });
        var h = new GetAllStockRequestsQueryHandler(_requests, _user);

        Assert.Equal(new[] { 1 }, (await h.Handle(new GetAllStockRequestsQuery(2), default)).Data!.Select(x => x.Id));

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(new[] { 2, 3 }, (await h.Handle(new GetAllStockRequestsQuery(2), default)).Data!.Select(x => x.Id));
        Assert.Equal(3, (await h.Handle(new GetAllStockRequestsQuery(), default)).Data!.Count);
        Assert.Equal(3, (await h.Handle(new GetAllStockRequestsQuery(0), default)).Data!.Count);
    }

    [Fact]
    public async Task One_stock_request_is_hidden_from_other_companies_unless_super_admin_and_cards_come_from_the_repository()
    {
        _requests.GetByIdWithLinesAsync(1, Arg.Any<CancellationToken>()).Returns(Req(1));
        _requests.GetByIdWithLinesAsync(2, Arg.Any<CancellationToken>()).Returns(Req(2, companyId: 2));
        var h = new GetStockRequestByIdQueryHandler(_requests, _user);

        Assert.Equal("SR-000001", (await h.Handle(new GetStockRequestByIdQuery(1), default)).Data!.DocumentNo);
        Assert.False((await h.Handle(new GetStockRequestByIdQuery(2), default)).Success);
        Assert.False((await h.Handle(new GetStockRequestByIdQuery(99), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await h.Handle(new GetStockRequestByIdQuery(2), default)).Success);

        var cards = new StockRequestCards(10, 4, 3, 2, 1);
        _requests.GetCardsAsync(1, Arg.Any<CancellationToken>()).Returns(cards);
        Assert.Equal(cards, await new GetStockRequestCardsQueryHandler(_requests, _user).Handle(new GetStockRequestCardsQuery(), default));
    }

    // ---- stock assets list ----

    private readonly IStockAssetRepository _assets = Substitute.For<IStockAssetRepository>();

    private static Item Asset(int id, string name, decimal? avg, decimal? last, params (int Wh, string Name, decimal Qty)[] stocks) => new()
    {
        Id = id, Name = name, Barcode = "b" + id, AverageCostAzn = avg, LastPurchasePriceAzn = last, Unit = UnitOfMeasure.Piece, Category = new StockCategory { Name = "Tools" },
        WarehouseStocks = stocks.Select(s => new StockRow { WarehouseId = s.Wh, Warehouse = new Warehouse { Id = s.Wh, Name = s.Name }, Quantity = s.Qty }).ToList(),
    };

    [Fact]
    public async Task Asset_value_is_the_total_quantity_at_the_average_cost_falling_back_to_the_last_price()
    {
        _assets.GetAssetItemsAsync(1, false, Arg.Any<CancellationToken>()).Returns(new List<Item>
        {
            Asset(1, "Chair", 10m, 99m, (2, "B-store", 3m), (1, "A-store", 2m), (3, "Empty", 0m)),
            Asset(2, "Lamp", null, 7.255m, (1, "A-store", 2m)),
            Asset(3, "Mystery", null, null, (1, "A-store", 4m)),
        });

        var r = await new GetStockAssetsQueryHandler(_assets, _user).Handle(new GetStockAssetsQuery(), default);

        var chair = r.Items[0];
        Assert.Equal((5m, 10m, 50m), (chair.TotalQuantity, chair.AverageCostAzn, chair.ValueAzn));
        Assert.Equal(new[] { "A-store", "B-store" }, chair.Warehouses.Select(w => w.WarehouseName));         // zero balances hidden, sorted by name
        Assert.Equal((7.255m, 14.51m), (r.Items[1].AverageCostAzn, r.Items[1].ValueAzn));                    // last price used, value rounded
        Assert.Equal((null, 0m), (r.Items[2].AverageCostAzn, r.Items[2].ValueAzn));                           // no cost known: worth nothing yet
        Assert.Equal(64.51m, r.TotalValueAzn);
    }

    // ---- asset history ----

    private readonly IStockWriteOffRepository _writeOffs = Substitute.For<IStockWriteOffRepository>();

    [Fact]
    public async Task The_history_names_each_operation_and_whether_it_raised_or_lowered_the_stock()
    {
        var at = new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc);
        _assets.GetAssetMovementsAsync(1, null, null, null, Arg.Any<CancellationToken>()).Returns(new List<StockMovement>
        {
            new() { Id = 1, StockItemId = 9, WarehouseId = 1, Type = StockMovementType.ManualIn, Quantity = 4m, MovementDate = at, CreatedByUserId = 5, Note = "gift", Warehouse = new Warehouse { Name = "Main" }, StockItem = new Item { Name = "Chair" } },
            new() { Id = 2, StockItemId = 9, WarehouseId = 1, Type = StockMovementType.WriteOffOut, SourceId = 70, Quantity = 1m, SourceDocumentNo = "WO-1" },
            new() { Id = 3, StockItemId = 9, WarehouseId = 1, Type = StockMovementType.WriteOffOut, SourceId = 71, Quantity = 1m },
            new() { Id = 4, StockItemId = 9, WarehouseId = 1, Type = StockMovementType.TransferOut, Quantity = 2m },
        });
        _assets.GetWriteOffReasonsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, StockWriteOffReason> { [70] = StockWriteOffReason.Broken });
        _writeOffs.GetUserNamesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, string> { [5] = "Ali" });

        var r = await new GetStockAssetHistoryQueryHandler(_assets, _writeOffs, _user).Handle(new GetStockAssetHistoryQuery(null, null, null), default);

        Assert.Equal(("Artım", true, "Ali", "Main", "Chair", "gift"), (r[0].Operation, r[0].IsIncrease, r[0].UserName, r[0].WarehouseName, r[0].StockItemName, r[0].Note));
        Assert.Equal(("Sınma", false, "WO-1"), (r[1].Operation, r[1].IsIncrease, r[1].DocumentNo));
        Assert.Equal("Azalma", r[2].Operation);                        // reason unknown
        Assert.Equal(("Transfer (çıxış)", false, (string?)null), (r[3].Operation, r[3].IsIncrease, r[3].UserName));
    }

    [Fact]
    public async Task The_history_period_is_turned_into_the_shops_business_day_window()
    {
        _assets.GetAssetMovementsAsync(default, default, default, default, default).ReturnsForAnyArgs(new List<StockMovement>());
        var from = new DateTime(2026, 3, 1);
        var to = new DateTime(2026, 3, 3);

        await new GetStockAssetHistoryQueryHandler(_assets, _writeOffs, _user).Handle(new GetStockAssetHistoryQuery(from, to, 9), default);

        await _assets.Received(1).GetAssetMovementsAsync(1, ReportPeriodResolver.StoreFromUtc(from), ReportPeriodResolver.StoreToUtc(to), 9, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(StockMovementType.PurchaseIn, true)]
    [InlineData(StockMovementType.StockEntryIn, true)]
    [InlineData(StockMovementType.TransferIn, true)]
    [InlineData(StockMovementType.SaleReturnIn, true)]
    [InlineData(StockMovementType.OrderConsumptionReversalIn, true)]
    [InlineData(StockMovementType.PurchaseReversalOut, false)]
    [InlineData(StockMovementType.PurchaseReturnOut, false)]
    [InlineData(StockMovementType.AdjustmentOut, false)]
    [InlineData(StockMovementType.OrderConsumptionOut, false)]
    public async Task Every_known_movement_type_has_a_label_and_the_right_direction(StockMovementType type, bool increase)
    {
        _assets.GetAssetMovementsAsync(default, default, default, default, default).ReturnsForAnyArgs(new List<StockMovement> { new() { Id = 1, Type = type, Quantity = 1m } });

        var r = await new GetStockAssetHistoryQueryHandler(_assets, _writeOffs, _user).Handle(new GetStockAssetHistoryQuery(null, null, null), default);

        Assert.NotEmpty(r.Single().Operation);
        Assert.Equal(increase, r.Single().IsIncrease);
    }

    // ---- manual increase ----

    private readonly IStockPurchaseRepository _purchases = Substitute.For<IStockPurchaseRepository>();
    private readonly IWarehouseStockRepository _warehouseStocks = Substitute.For<IWarehouseStockRepository>();
    private readonly IStockMovementRepository _movements = Substitute.For<IStockMovementRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IDbContextTransaction _tx = Substitute.For<IDbContextTransaction>();

    private CreateStockAssetIncreaseCommandHandler Increase()
    {
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_tx);
        return new(_purchases, _warehouseStocks, _movements, _user, _uow);
    }

    private static CreateStockAssetIncreaseCommand Inc(decimal qty, string? note = null) =>
        new(new CreateStockAssetIncreaseRequest { WarehouseId = 3, StockItemId = 9, Quantity = qty, Note = note });

    [Fact]
    public async Task A_manual_increase_with_nothing_to_add_a_missing_warehouse_or_a_missing_item_is_refused()
    {
        var h = Increase();
        Assert.False((await h.Handle(Inc(0m), default)).Success);
        Assert.False((await h.Handle(Inc(-1m), default)).Success);

        Assert.False((await h.Handle(Inc(2m), default)).Success);                                   // warehouse unknown
        _purchases.WarehouseExistsAsync(1, 3, Arg.Any<CancellationToken>()).Returns(true);
        _purchases.GetStockItemsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Item>());
        Assert.False((await h.Handle(Inc(2m), default)).Success);                                   // item unknown

        await _movements.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _uow.DidNotReceiveWithAnyArgs().BeginTransactionAsync(default);
    }

    [Fact]
    public async Task A_manual_increase_adds_to_the_balance_records_a_movement_and_commits()
    {
        _purchases.WarehouseExistsAsync(1, 3, Arg.Any<CancellationToken>()).Returns(true);
        _purchases.GetStockItemsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Item> { new() { Id = 9, Unit = UnitOfMeasure.Piece } });
        var row = new StockRow { WarehouseId = 3, StockItemId = 9, Quantity = 5m };
        _warehouseStocks.GetOrCreateZeroBalanceAsync(1, 3, 9, (int)UnitOfMeasure.Piece, 5, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(row);
        StockMovement? moved = null;
        await _movements.AddAsync(Arg.Do<StockMovement>(m => moved = m), Arg.Any<CancellationToken>());

        var r = await Increase().Handle(Inc(2.5m, "  found in storage "), default);

        Assert.True(r.Success);
        Assert.Equal(7.5m, row.Quantity);
        Assert.Equal(5, row.LastModifiedByUserId);
        Assert.Equal((StockMovementType.ManualIn, StockMovementSourceType.StockAdjustment, 3, 2.5m, "found in storage"), (moved!.Type, moved.SourceType, moved.WarehouseId, moved.Quantity, moved.Note));
        Assert.Equal(3, moved.ToWarehouseId);
        Assert.Null(moved.FromWarehouseId);
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_blank_note_gets_the_default_text_and_a_failure_rolls_the_transaction_back()
    {
        _purchases.WarehouseExistsAsync(1, 3, Arg.Any<CancellationToken>()).Returns(true);
        _purchases.GetStockItemsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Item> { new() { Id = 9 } });
        _warehouseStocks.GetOrCreateZeroBalanceAsync(default, default, default, default, default, default, default).ReturnsForAnyArgs(new StockRow());
        StockMovement? moved = null;
        await _movements.AddAsync(Arg.Do<StockMovement>(m => moved = m), Arg.Any<CancellationToken>());

        await Increase().Handle(Inc(1m, "  "), default);
        Assert.Equal("Əl ilə artım", moved!.Note);

        _movements.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("db down"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Increase().Handle(Inc(1m), default));
        await _tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }
}
