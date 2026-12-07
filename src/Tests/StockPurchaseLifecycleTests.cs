using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Notifications;
using Application.StockPurchase.Commands.Cancel;
using Application.StockPurchase.Commands.Delete;
using Application.StockPurchase.Commands.Reject;
using Application.StockPurchase.Commands.Return;
using Application.StockPurchase.Commands.Submit;
using Application.StockPurchase.Dtos.Request;
using Domain.Constants;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Purchase = Domain.Entities.WarehouseAndStock.StockPurchase;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

/// <summary>
/// What happens to a purchase around approval: sending it for approval, rejecting it, deleting a draft, cancelling an approved one and
/// handing goods back to the supplier. Cancel and return move stock and money, so their guards (status, enough goods still in the
/// warehouse, nothing returned twice, a concurrent edit) are pinned.
/// </summary>
public class StockPurchaseLifecycleTests
{
    private readonly IStockPurchaseRepository _purchases = Substitute.For<IStockPurchaseRepository>();
    private readonly IWarehouseStockRepository _warehouse = Substitute.For<IWarehouseStockRepository>();
    private readonly IStockMovementRepository _movements = Substitute.For<IStockMovementRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IDbContextTransaction _tx = Substitute.For<IDbContextTransaction>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly StockRow _stock = new() { Quantity = 100 };

    public StockPurchaseLifecycleTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_tx);
        _purchases.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        _warehouse.GetByWarehouseAndStockItemAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(_stock);
    }

    private StockNotifier Notifier() => new(_identity, _notifications, _user, NullLogger<StockNotifier>.Instance);

    private Purchase Make(StockPurchaseStatus status, int companyId = 1, decimal paid = 0, decimal qty = 10, decimal price = 3m)
    {
        var item = new StockItem { Id = 7, Name = "Un", Unit = UnitOfMeasure.Kg };
        var purchase = new Purchase
        {
            Id = 1, CompanyId = companyId, WarehouseId = 2, DocumentNo = "P-1", Status = status, PaidAmountAzn = paid, CreatedByUserId = 8,
            Lines = { new StockPurchaseLine { Id = 11, StockItemId = 7, StockItem = item, Quantity = qty, UnitPriceAzn = price } },
        };
        _purchases.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(purchase);
        return purchase;
    }

    // ---- submit ----

    private Task<Application.Common.Responce.BaseResponse> Submit() =>
        new SubmitStockPurchaseCommandHandler(_purchases, _user, _audit, Notifier()).Handle(new SubmitStockPurchaseCommand(1), default);

    [Fact]
    public async Task A_draft_is_sent_for_approval_stamped_audited_and_the_approvers_are_told()
    {
        var purchase = Make(StockPurchaseStatus.Draft);
        _identity.GetUserIdsWithPermissionAsync(1, AppPermissions.StockPurchaseApprove, Arg.Any<CancellationToken>()).Returns(new List<int> { 20, 5 });

        var result = await Submit();

        Assert.True(result.Success);
        Assert.Equal(StockPurchaseStatus.Pending, purchase.Status);
        Assert.NotNull(purchase.SubmittedAtUtc);
        Assert.Equal(5, purchase.LastModifiedByUserId);
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.ActionType == "Submit"), Arg.Any<CancellationToken>());
        // the submitter (user 5) is not told about their own action
        await _notifications.Received(1).CreateAsync(20, 1, Arg.Any<string>(), Arg.Any<string>(), "StockPurchase", 1, "StockPurchase", 5, Arg.Any<CancellationToken>());
        await _notifications.DidNotReceive().CreateAsync(5, Arg.Any<int>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(StockPurchaseStatus.Pending)]
    [InlineData(StockPurchaseStatus.Completed)]
    [InlineData(StockPurchaseStatus.Rejected)]
    public async Task Only_a_draft_can_be_sent_for_approval(StockPurchaseStatus status)
    {
        var purchase = Make(status);

        Assert.False((await Submit()).Success);
        Assert.Equal(status, purchase.Status);
        _purchases.DidNotReceive().Update(Arg.Any<Purchase>());
    }

    [Fact]
    public async Task A_broken_audit_log_or_notification_does_not_stop_the_submit()
    {
        var purchase = Make(StockPurchaseStatus.Draft);
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException());
        _identity.GetUserIdsWithPermissionAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns<List<int>>(_ => throw new InvalidOperationException());

        Assert.True((await Submit()).Success);
        Assert.Equal(StockPurchaseStatus.Pending, purchase.Status);
    }

    // ---- reject ----

    private Task<Application.Common.Responce.BaseResponse> Reject() =>
        new RejectStockPurchaseCommandHandler(_purchases, _user, _audit, Notifier()).Handle(new RejectStockPurchaseCommand(1), default);

    [Fact]
    public async Task A_pending_purchase_is_rejected_and_its_creator_is_told()
    {
        var purchase = Make(StockPurchaseStatus.Pending);

        var result = await Reject();

        Assert.True(result.Success);
        Assert.Equal(StockPurchaseStatus.Rejected, purchase.Status);
        await _notifications.Received(1).CreateAsync(8, 1, Arg.Any<string>(), Arg.Any<string>(), "StockPurchase", 1, "StockPurchase", 5, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(StockPurchaseStatus.Draft)]
    [InlineData(StockPurchaseStatus.Completed)]
    public async Task Only_a_pending_purchase_can_be_rejected(StockPurchaseStatus status)
    {
        var purchase = Make(status);

        Assert.False((await Reject()).Success);
        Assert.Equal(status, purchase.Status);
    }

    [Fact]
    public async Task Another_companys_purchase_is_not_found_for_submit_reject_and_delete()
    {
        Make(StockPurchaseStatus.Pending, companyId: 2);

        Assert.False((await Submit()).Success);
        Assert.False((await Reject()).Success);
        Assert.False((await new DeleteStockPurchaseCommandHandler(_purchases, _user).Handle(new DeleteStockPurchaseCommand(1), default)).Success);
        _purchases.DidNotReceive().Update(Arg.Any<Purchase>());
        _purchases.DidNotReceive().Remove(Arg.Any<Purchase>());
    }

    // ---- delete ----

    [Fact]
    public async Task Only_a_draft_can_be_deleted()
    {
        var handler = new DeleteStockPurchaseCommandHandler(_purchases, _user);
        Make(StockPurchaseStatus.Pending);
        Assert.False((await handler.Handle(new DeleteStockPurchaseCommand(1), default)).Success);
        _purchases.DidNotReceive().Remove(Arg.Any<Purchase>());

        var draft = Make(StockPurchaseStatus.Draft);
        Assert.True((await handler.Handle(new DeleteStockPurchaseCommand(1), default)).Success);
        _purchases.Received(1).Remove(draft);
    }

    // ---- cancel ----

    private Task<Application.Common.Responce.BaseResponse> Cancel() =>
        new CancelStockPurchaseCommandHandler(_purchases, _warehouse, _movements, _user, _uow, _audit, NullLogger<CancelStockPurchaseCommandHandler>.Instance)
            .Handle(new CancelStockPurchaseCommand(1), default);

    [Fact]
    public async Task Cancelling_an_approved_purchase_takes_the_goods_out_and_writes_a_reversal_movement()
    {
        var purchase = Make(StockPurchaseStatus.Completed, qty: 10);

        var result = await Cancel();

        Assert.True(result.Success);
        Assert.Equal(StockPurchaseStatus.Cancelled, purchase.Status);
        Assert.Equal(5, purchase.CancelledByUserId);
        Assert.NotNull(purchase.CancelledAtUtc);
        Assert.Equal(90, _stock.Quantity);
        await _movements.Received(1).AddAsync(
            Arg.Is<StockMovement>(m => m.Type == StockMovementType.PurchaseReversalOut && m.Quantity == 10 && m.SourceId == 1 && m.FromWarehouseId == 2),
            Arg.Any<CancellationToken>());
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cancelling_a_paid_purchase_tells_the_user_about_the_money_to_settle()
    {
        Make(StockPurchaseStatus.Completed, paid: 12.5m);

        var result = await Cancel();

        Assert.True(result.Success);
        Assert.Contains("12.50", result.Message);
    }

    [Theory]
    [InlineData(StockPurchaseStatus.Draft)]
    [InlineData(StockPurchaseStatus.Pending)]
    [InlineData(StockPurchaseStatus.Cancelled)]
    public async Task Only_an_approved_purchase_can_be_cancelled(StockPurchaseStatus status)
    {
        Make(status);

        Assert.False((await Cancel()).Success);
        Assert.Equal(100, _stock.Quantity);
        await _movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_purchase_with_a_return_cannot_be_cancelled()
    {
        var purchase = Make(StockPurchaseStatus.Completed);
        purchase.Returns.Add(new StockPurchaseReturn { Lines = { new StockPurchaseReturnLine { StockPurchaseLineId = 11, StockItemId = 7, Quantity = 1, UnitPriceAzn = 3m } } });

        var result = await Cancel();

        Assert.False(result.Success);
        Assert.Equal(StockPurchaseStatus.Completed, purchase.Status);
        Assert.Equal(100, _stock.Quantity);
    }

    [Fact]
    public async Task If_part_of_the_goods_is_already_gone_nothing_is_cancelled_and_the_transaction_is_rolled_back()
    {
        var purchase = Make(StockPurchaseStatus.Completed, qty: 10);
        _stock.Quantity = 4;

        var result = await Cancel();

        Assert.False(result.Success);
        Assert.Contains("Un", result.Message);
        Assert.Equal(StockPurchaseStatus.Completed, purchase.Status);
        Assert.Equal(4, _stock.Quantity);
        await _tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_stock_row_counts_as_no_goods_for_cancel()
    {
        Make(StockPurchaseStatus.Completed);
        _warehouse.GetByWarehouseAndStockItemAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns((StockRow?)null);

        Assert.False((await Cancel()).Success);
    }

    [Fact]
    public async Task A_concurrent_edit_during_cancel_rolls_everything_back()
    {
        Make(StockPurchaseStatus.Completed);
        _purchases.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        var result = await Cancel();

        Assert.False(result.Success);
        await _tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    // ---- return to the supplier ----

    private Task<Application.Common.Responce.BaseResponse> Return(params (int Line, decimal Qty)[] lines) =>
        new ReturnStockPurchaseCommandHandler(_purchases, _warehouse, _movements, _user, _uow, _audit, NullLogger<ReturnStockPurchaseCommandHandler>.Instance)
            .Handle(new ReturnStockPurchaseCommand(1, new ReturnStockPurchaseRequest
            {
                Note = "  xarab  ",
                Lines = lines.Select(l => new ReturnStockPurchaseLineRequest { StockPurchaseLineId = l.Line, Quantity = l.Qty }).ToList(),
            }), default);

    [Fact]
    public async Task Returning_goods_lowers_the_stock_records_the_return_and_reports_the_remaining_debt()
    {
        var purchase = Make(StockPurchaseStatus.Completed, qty: 10, price: 3m);   // total 30

        var result = await Return((11, 4m));

        Assert.True(result.Success);
        Assert.Equal(96, _stock.Quantity);
        var ret = Assert.Single(purchase.Returns);
        Assert.Equal("xarab", ret.Note);
        Assert.Equal(4m, ret.Lines.Single().Quantity);
        Assert.Equal(3m, ret.Lines.Single().UnitPriceAzn);
        Assert.Contains("12.00", result.Message);        // 4 x 3 handed back
        Assert.Contains("18.00", result.Message);        // 30 - 12 still owed
        await _movements.Received(1).AddAsync(Arg.Is<StockMovement>(m => m.Type == StockMovementType.PurchaseReturnOut && m.Quantity == 4), Arg.Any<CancellationToken>());
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_return_after_payment_reports_what_the_supplier_owes_back()
    {
        Make(StockPurchaseStatus.Completed, paid: 30m, qty: 10, price: 3m);

        var result = await Return((11, 5m));

        Assert.True(result.Success);
        Assert.Contains("15.00", result.Message);        // paid 30, kept 15 worth: 15 overpaid
        Assert.Contains("geri borclu", result.Message);
    }

    [Fact]
    public async Task The_same_line_typed_twice_is_one_return_of_the_sum()
    {
        var purchase = Make(StockPurchaseStatus.Completed, qty: 10);

        await Return((11, 2m), (11, 3m));

        Assert.Equal(5m, purchase.Returns.Single().Lines.Single().Quantity);
        Assert.Equal(95, _stock.Quantity);
    }

    [Fact]
    public async Task Only_what_is_still_returnable_can_be_returned_across_several_returns()
    {
        var purchase = Make(StockPurchaseStatus.Completed, qty: 10);
        purchase.Returns.Add(new StockPurchaseReturn { Lines = { new StockPurchaseReturnLine { StockPurchaseLineId = 11, StockItemId = 7, Quantity = 7, UnitPriceAzn = 3m } } });

        var tooMuch = await Return((11, 4m));
        var enough = await Return((11, 3m));

        Assert.False(tooMuch.Success);
        Assert.Contains("3", tooMuch.Message);
        Assert.True(enough.Success);
        Assert.Equal(2, purchase.Returns.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task A_return_quantity_must_be_positive(int quantity)
    {
        Make(StockPurchaseStatus.Completed);

        Assert.False((await Return((11, quantity))).Success);
        Assert.Equal(100, _stock.Quantity);
    }

    [Fact]
    public async Task A_return_needs_a_line_and_the_line_must_belong_to_the_purchase()
    {
        Make(StockPurchaseStatus.Completed);

        Assert.False((await Return()).Success);
        Assert.False((await Return((999, 1m))).Success);
        await _movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(StockPurchaseStatus.Draft)]
    [InlineData(StockPurchaseStatus.Pending)]
    [InlineData(StockPurchaseStatus.Cancelled)]
    public async Task Goods_can_only_be_returned_from_an_approved_purchase(StockPurchaseStatus status)
    {
        Make(status);

        Assert.False((await Return((11, 1m))).Success);
    }

    [Fact]
    public async Task Goods_already_used_cannot_be_handed_back_and_nothing_changes()
    {
        var purchase = Make(StockPurchaseStatus.Completed, qty: 10);
        _stock.Quantity = 2;

        var result = await Return((11, 5m));

        Assert.False(result.Success);
        Assert.Equal(2, _stock.Quantity);
        Assert.Empty(purchase.Returns);
        await _tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_concurrent_edit_during_a_return_is_reported_and_rolled_back()
    {
        Make(StockPurchaseStatus.Completed);
        _purchases.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        var result = await Return((11, 1m));

        Assert.False(result.Success);
        await _tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }
}
