using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Notifications;
using Application.StockWriteOffs.Commands.CreateStockWriteOff;
using Application.StockWriteOffs.Dtos.Request;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

public class StockWriteOffTests
{
    private sealed class Fixture
    {
        public IStockWriteOffRepository WriteOffs = Substitute.For<IStockWriteOffRepository>();
        public IStockPurchaseRepository Purchases = Substitute.For<IStockPurchaseRepository>();
        public IWarehouseStockRepository Warehouse = Substitute.For<IWarehouseStockRepository>();
        public IStockMovementRepository Movements = Substitute.For<IStockMovementRepository>();
        public IUnitOfWork Uow = Substitute.For<IUnitOfWork>();
        public IDbContextTransaction Tx = Substitute.For<IDbContextTransaction>();
        public StockRow? Balance;

        public Fixture(decimal onHand, bool warehouseExists = true, StockItem? item = null)
        {
            var user = Substitute.For<ICurrentUserService>();
            user.CompanyId.Returns(1);
            user.UserId.Returns(5);
            Uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Tx);
            Purchases.WarehouseExistsAsync(1, 2, Arg.Any<CancellationToken>()).Returns(warehouseExists);
            Purchases.GetStockItemsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
                .Returns(new List<StockItem> { item ?? new StockItem { Id = 7, Name = "Meat", AverageCostAzn = 12m } }.Where(_ => item is not null || true).ToList());
            Balance = onHand < 0 ? null : new StockRow { Quantity = onHand };
            Warehouse.GetByWarehouseAndStockItemAsync(1, 2, 7, Arg.Any<CancellationToken>()).Returns(Balance);
            User = user;
        }

        public ICurrentUserService User { get; }

        public CreateStockWriteOffCommandHandler Handler() => new(
            WriteOffs, Purchases, Warehouse, Movements, User, Uow,
            new StockNotifier(Substitute.For<IIdentityAdminService>(), Substitute.For<INotificationService>(), User, NullLogger<StockNotifier>.Instance));
    }

    private static CreateStockWriteOffCommand Cmd(decimal qty, StockWriteOffReason reason = StockWriteOffReason.Spoiled, int? purchaseId = null) =>
        new(new CreateStockWriteOffRequest { WarehouseId = 2, StockItemId = 7, Quantity = qty, Reason = reason, StockPurchaseId = purchaseId, Note = " old " });

    [Fact]
    public async Task A_write_off_takes_the_goods_out_and_records_cost_and_movement()
    {
        var f = new Fixture(onHand: 20);

        var result = await f.Handler().Handle(Cmd(8), default);

        Assert.True(result.Success);
        Assert.Equal(12, f.Balance!.Quantity);
        await f.WriteOffs.Received(1).AddAsync(
            Arg.Is<StockWriteOff>(w => w.Quantity == 8 && w.UnitCostAzn == 12m && w.Reason == StockWriteOffReason.Spoiled && w.Note == "old"), Arg.Any<CancellationToken>());
        await f.Movements.Received(1).AddAsync(Arg.Is<StockMovement>(m => m.Type == StockMovementType.WriteOffOut && m.Quantity == 8), Arg.Any<CancellationToken>());
        await f.Tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Writing_off_more_than_there_is_is_refused_and_nothing_changes()
    {
        var f = new Fixture(onHand: 5);

        var result = await f.Handler().Handle(Cmd(5.5m), default);

        Assert.False(result.Success);
        Assert.Equal(5, f.Balance!.Quantity);
        await f.WriteOffs.DidNotReceive().AddAsync(Arg.Any<StockWriteOff>(), Arg.Any<CancellationToken>());
        await f.Tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Writing_off_everything_is_allowed()
    {
        var f = new Fixture(onHand: 5);
        Assert.True((await f.Handler().Handle(Cmd(5), default)).Success);
        Assert.Equal(0, f.Balance!.Quantity);
    }

    [Fact]
    public async Task An_item_that_was_never_in_the_warehouse_cannot_be_written_off()
    {
        var f = new Fixture(onHand: -1);
        Assert.False((await f.Handler().Handle(Cmd(1), default)).Success);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task The_quantity_must_be_positive(double qty)
    {
        var f = new Fixture(onHand: 20);
        Assert.False((await f.Handler().Handle(Cmd((decimal)qty), default)).Success);
        await f.Uow.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_reason_is_refused()
    {
        var f = new Fixture(onHand: 20);
        Assert.False((await f.Handler().Handle(Cmd(1, (StockWriteOffReason)999), default)).Success);
    }

    [Fact]
    public async Task A_warehouse_of_another_company_is_not_found()
    {
        var f = new Fixture(onHand: 20, warehouseExists: false);
        Assert.False((await f.Handler().Handle(Cmd(1), default)).Success);
    }

    [Fact]
    public async Task A_purchase_of_another_company_cannot_be_linked()
    {
        var f = new Fixture(onHand: 20);
        f.Purchases.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(new Domain.Entities.WarehouseAndStock.StockPurchase { Id = 9, CompanyId = 2 });

        Assert.False((await f.Handler().Handle(Cmd(1, purchaseId: 9), default)).Success);
    }
}
