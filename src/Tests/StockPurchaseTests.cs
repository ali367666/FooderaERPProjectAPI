using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Notifications;
using Application.StockPurchase.Commands.Approve;
using Application.StockPurchase.Commands.Pay;
using Application.StockPurchase.Dtos.Request;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Purchase = Domain.Entities.WarehouseAndStock.StockPurchase;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

public class ApproveStockPurchaseTests
{
    private sealed class Fixture
    {
        public IStockPurchaseRepository Purchases = Substitute.For<IStockPurchaseRepository>();
        public IWarehouseStockRepository Warehouse = Substitute.For<IWarehouseStockRepository>();
        public IStockMovementRepository Movements = Substitute.For<IStockMovementRepository>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();
        public IUnitOfWork Uow = Substitute.For<IUnitOfWork>();
        public IDbContextTransaction Tx = Substitute.For<IDbContextTransaction>();
        public StockRow Balance = new() { Quantity = 0 };

        public Fixture(Purchase? purchase, StockItem item, decimal onHand = 0)
        {
            User.IsSuperAdmin.Returns(false);
            User.CompanyId.Returns(1);
            User.UserId.Returns(5);
            Uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Tx);
            Purchases.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(purchase);
            Purchases.GetStockItemsAsync(Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<StockItem> { item });
            Purchases.GetTotalStockQuantityAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(onHand);
            Purchases.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
            Warehouse.GetOrCreateZeroBalanceAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(Balance);
        }

        public ApproveStockPurchaseCommandHandler Handler() => new(
            Purchases, Warehouse, Movements, User, Uow, Substitute.For<IAuditLogService>(),
            NullLogger<ApproveStockPurchaseCommandHandler>.Instance,
            new StockNotifier(Substitute.For<IIdentityAdminService>(), Substitute.For<INotificationService>(), User, NullLogger<StockNotifier>.Instance));
    }

    private static StockItem Item(decimal? averageCost = null) => new() { Id = 7, Name = "Flour", Unit = UnitOfMeasure.Kg, AverageCostAzn = averageCost };

    private static Purchase Pending(StockItem item, decimal qty, decimal price, StockPurchaseStatus status = StockPurchaseStatus.Pending) => new()
    {
        Id = 1, CompanyId = 1, WarehouseId = 2, DocumentNo = "P-1", Status = status,
        Lines = { new StockPurchaseLine { StockItemId = item.Id, StockItem = item, Quantity = qty, UnitPriceAzn = price } }
    };

    [Fact]
    public async Task Approving_adds_the_goods_to_the_warehouse_and_records_the_movement()
    {
        var item = Item();
        var purchase = Pending(item, 10, 2m);
        var f = new Fixture(purchase, item);

        var result = await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default);

        Assert.True(result.Success);
        Assert.Equal(StockPurchaseStatus.Completed, purchase.Status);
        Assert.Equal(10, f.Balance.Quantity);
        Assert.Equal(5, purchase.ApprovedByUserId);
        await f.Movements.Received(1).AddAsync(
            Arg.Is<StockMovement>(m => m.Type == StockMovementType.PurchaseIn && m.Quantity == 10 && m.WarehouseId == 2 && m.SourceId == 1), Arg.Any<CancellationToken>());
        await f.Tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_no_earlier_stock_the_average_cost_is_this_purchases_price()
    {
        var item = Item();
        var f = new Fixture(Pending(item, 10, 2m), item, onHand: 0);

        await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default);

        Assert.Equal(2m, item.AverageCostAzn);
        Assert.Equal(2m, item.LastPurchasePriceAzn);
    }

    [Fact]
    public async Task The_average_cost_is_weighted_by_what_was_already_on_hand()
    {
        var item = Item(averageCost: 4m);
        // 10 on hand at 4 + 10 bought at 2 → (40 + 20) / 20 = 3
        var f = new Fixture(Pending(item, 10, 2m), item, onHand: 10);

        await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default);

        Assert.Equal(3m, item.AverageCostAzn);
    }

    [Fact]
    public async Task Only_a_pending_purchase_can_be_approved()
    {
        var item = Item();
        var purchase = Pending(item, 10, 2m, StockPurchaseStatus.Completed);
        var f = new Fixture(purchase, item);

        var result = await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default);

        Assert.False(result.Success);
        Assert.Equal(0, f.Balance.Quantity);
        await f.Movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_purchase_of_another_company_is_not_found()
    {
        var item = Item();
        var purchase = Pending(item, 10, 2m);
        purchase.CompanyId = 2;
        var f = new Fixture(purchase, item);

        Assert.False((await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default)).Success);
    }

    [Fact]
    public async Task A_purchase_without_lines_is_refused()
    {
        var item = Item();
        var purchase = Pending(item, 10, 2m);
        purchase.Lines.Clear();
        var f = new Fixture(purchase, item);

        Assert.False((await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default)).Success);
    }

    [Fact]
    public async Task When_someone_else_approved_first_nothing_is_committed()
    {
        var item = Item();
        var f = new Fixture(Pending(item, 10, 2m), item);
        f.Purchases.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        var result = await f.Handler().Handle(new ApproveStockPurchaseCommand(1), default);

        Assert.False(result.Success);
        await f.Tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await f.Tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }
}

public class PayStockPurchaseTests
{
    private static (PayStockPurchaseCommandHandler Handler, Purchase Purchase, IStockPurchaseRepository Repo) Build(
        decimal total = 100m, decimal alreadyPaid = 0m, StockPurchaseStatus status = StockPurchaseStatus.Completed, int companyId = 1)
    {
        var item = new StockItem { Id = 7, Name = "Flour" };
        var purchase = new Purchase
        {
            Id = 1, CompanyId = companyId, DocumentNo = "P-1", Status = status, PaidAmountAzn = alreadyPaid,
            Lines = { new StockPurchaseLine { StockItemId = 7, StockItem = item, Quantity = 1, UnitPriceAzn = total } }
        };
        var repo = Substitute.For<IStockPurchaseRepository>();
        repo.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(purchase);
        repo.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        user.UserId.Returns(5);
        return (new PayStockPurchaseCommandHandler(repo, user, Substitute.For<IAuditLogService>(), NullLogger<PayStockPurchaseCommandHandler>.Instance), purchase, repo);
    }

    private static PayStockPurchaseCommand Cmd(decimal amount, string? note = null) => new(1, new PayStockPurchaseRequest { Amount = amount, Note = note });

    [Fact]
    public async Task A_part_payment_lowers_the_debt_and_is_kept_in_the_history()
    {
        var (handler, purchase, _) = Build(total: 100m);

        var result = await handler.Handle(Cmd(40m, " cash "), default);

        Assert.True(result.Success);
        Assert.Equal(40m, purchase.PaidAmountAzn);
        var payment = Assert.Single(purchase.Payments);
        Assert.Equal(40m, payment.Amount);
        Assert.Equal(60m, payment.RemainingAfterAzn);
        Assert.Equal("cash", payment.Note);
    }

    [Fact]
    public async Task Paying_the_rest_closes_the_debt()
    {
        var (handler, purchase, _) = Build(total: 100m, alreadyPaid: 70m);

        var result = await handler.Handle(Cmd(30m), default);

        Assert.True(result.Success);
        Assert.Contains("tam bağlandı", result.Message);
        Assert.Equal(100m, purchase.PaidAmountAzn);
    }

    [Fact]
    public async Task A_payment_above_what_is_owed_is_refused()
    {
        var (handler, purchase, repo) = Build(total: 100m, alreadyPaid: 70m);

        var result = await handler.Handle(Cmd(30.01m), default);

        Assert.False(result.Success);
        Assert.Equal(70m, purchase.PaidAmountAzn);
        await repo.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(0.004)]
    public async Task The_amount_must_be_positive_after_rounding(double amount)
    {
        var (handler, _, _) = Build();
        Assert.False((await handler.Handle(Cmd((decimal)amount), default)).Success);
    }

    [Fact]
    public async Task A_purchase_that_is_not_approved_cannot_be_paid()
    {
        var (handler, _, _) = Build(status: StockPurchaseStatus.Pending);
        Assert.False((await handler.Handle(Cmd(10m), default)).Success);
    }

    [Fact]
    public async Task A_purchase_of_another_company_is_not_found()
    {
        var (handler, _, _) = Build(companyId: 2);
        Assert.False((await handler.Handle(Cmd(10m), default)).Success);
    }

    [Fact]
    public async Task Two_payments_at_once_cannot_overwrite_each_other()
    {
        var (handler, _, repo) = Build();
        repo.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Assert.False((await handler.Handle(Cmd(10m), default)).Success);
    }
}
