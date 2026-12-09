using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Notifications;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Notifications;
using Application.StoreMode.Stock.Commands.AdjustStoreStock;
using Application.StoreMode.Trade.Commands.CancelStorePurchase;
using Application.StoreMode.Trade.Commands.ConfirmStorePurchase;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.SubmitStoreTransfer;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Who is told when a store purchase, transfer or write-off happens; a failed notification never fails the command.</summary>
public class StoreWarehouseNotificationTests
{
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IStockAlertRepository _repo = Substitute.For<IStockAlertRepository>();

    public StoreWarehouseNotificationTests()
    {
        _user.UserId.Returns(5);
        _user.CompanyId.Returns(1);
        _identity.GetUserIdsWithPermissionAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new List<int> { 6 });
    }

    private Task<TResponse> Run<TRequest, TResponse>(TRequest request, TResponse response) where TRequest : notnull
    {
        var behavior = new StoreWarehouseNotificationBehavior<TRequest, TResponse>(
            new StoreNotifier(_identity, _notifications, _user, NullLogger<StoreNotifier>.Instance),
            new StockNotifier(_identity, _notifications, _user, NullLogger<StockNotifier>.Instance),
            _repo, _user, NullLogger<StoreWarehouseNotificationBehavior<TRequest, TResponse>>.Instance);
        return behavior.Handle(request, () => Task.FromResult(response), default);
    }

    private static StorePurchaseResponse Purchase() => new() { Id = 9, DocumentNo = "AL-9", WarehouseName = "Əsas" };

    [Fact]
    public async Task A_new_purchase_tells_those_who_confirm_but_saving_an_existing_one_does_not()
    {
        await Run(new SaveStorePurchaseCommand(null, null!), Purchase());
        await _notifications.Received(1).CreateAsync(6, 1, "Təsdiq gözləyən mal alışı", Arg.Is<string>(m => m.Contains("AL-9")), "StorePurchase", 9, "StorePurchase", 5, Arg.Any<CancellationToken>());

        _notifications.ClearReceivedCalls();
        await Run(new SaveStorePurchaseCommand(9, null!), Purchase());
        await _notifications.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task Confirming_or_cancelling_a_purchase_tells_the_one_who_made_it()
    {
        _repo.GetStorePurchaseCreatorAsync(9, 1, Arg.Any<CancellationToken>()).Returns(7);

        await Run(new ConfirmStorePurchaseCommand(9, null!), Purchase());
        await Run(new CancelStorePurchaseCommand(9, null!), Purchase());

        await _notifications.Received(1).CreateAsync(7, 1, "Mal alışı təsdiqləndi", Arg.Any<string>(), "StorePurchase", 9, "StorePurchase", 5, Arg.Any<CancellationToken>());
        await _notifications.Received(1).CreateAsync(7, 1, "Mal alışı ləğv edildi", Arg.Any<string>(), "StorePurchase", 9, "StorePurchase", 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_maker_is_not_told_about_their_own_action_and_an_unknown_maker_gets_nothing()
    {
        _repo.GetStorePurchaseCreatorAsync(9, 1, Arg.Any<CancellationToken>()).Returns(5);           // the actor themself
        await Run(new ConfirmStorePurchaseCommand(9, null!), Purchase());
        _repo.GetStorePurchaseCreatorAsync(9, 1, Arg.Any<CancellationToken>()).Returns((int?)null);
        await Run(new ConfirmStorePurchaseCommand(9, null!), Purchase());

        await _notifications.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task A_submitted_transfer_tells_the_shippers_and_a_cancelled_one_its_maker()
    {
        var transfer = new StoreTransferResponse { Id = 4, DocumentNo = "TR-4", FromWarehouseName = "A", ToWarehouseName = "B" };
        _repo.GetStoreTransferCreatorAsync(4, 1, Arg.Any<CancellationToken>()).Returns(8);

        await Run(new SubmitStoreTransferCommand(4), transfer);
        await Run(new CancelStoreTransferCommand(4), transfer);

        await _notifications.Received(1).CreateAsync(6, 1, "Təsdiq gözləyən transfer", Arg.Is<string>(m => m.Contains("A → B")), "StoreTransfer", 4, "StoreTransfer", 5, Arg.Any<CancellationToken>());
        await _notifications.Received(1).CreateAsync(8, 1, "Transfer ləğv edildi", Arg.Any<string>(), "StoreTransfer", 4, "StoreTransfer", 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Taking_goods_out_is_announced_with_the_reason_but_adding_goods_is_not()
    {
        var balance = new StoreStockBalanceResponse { ProductName = "Süd", WarehouseName = "Əsas" };
        var writeOff = new AdjustStoreStockRequest { ProductId = 20, Quantity = 3, Type = StoreStockMovementType.AdjustmentDecrease, Reason = "  xarab olub " };

        await Run(new AdjustStoreStockCommand(writeOff), balance);
        await _notifications.Received(1).CreateAsync(6, 1, "Anbardan mal silindi",
            Arg.Is<string>(m => m.Contains("\"Süd\"") && m.Contains("xarab olub") && !m.Contains("  xarab")), "StoreStockAdjustment", 20, "StoreProduct", 5, Arg.Any<CancellationToken>());

        _notifications.ClearReceivedCalls();
        writeOff.Type = StoreStockMovementType.AdjustmentIncrease;
        await Run(new AdjustStoreStockCommand(writeOff), balance);
        await _notifications.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public async Task A_notification_failure_never_fails_the_command()
    {
        _identity.GetUserIdsWithPermissionAsync(default, default!, default).ReturnsForAnyArgs<Task<List<int>>>(_ => throw new TimeoutException());

        var result = await Run(new SubmitStoreTransferCommand(4), new StoreTransferResponse { Id = 4, DocumentNo = "TR-4", FromWarehouseName = "A", ToWarehouseName = "B" });

        Assert.Equal(4, result.Id);
    }
}
