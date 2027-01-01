using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.Cancel;
using Application.Shift.Commands;
using Application.Shift.Dtos;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class CancelOrderTests
{
    private sealed class Fixture
    {
        public IOrderRepository Orders = Substitute.For<IOrderRepository>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();
        public IOrderCancellationRepository Cancellations = Substitute.For<IOrderCancellationRepository>();
        public IRecipeStockDeductionService Stock = Substitute.For<IRecipeStockDeductionService>();

        public Fixture(Order? order, int userId = 5)
        {
            User.CompanyId.Returns(1);
            User.UserId.Returns(userId);
            Orders.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(order);
        }

        public CancelOrderCommandHandler Handler()
        {
            var settings = Substitute.For<ICompanySettingsRepository>();
            settings.GetByCompanyIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new CompanySettings { KitchenApprovalRequired = true });
            return new(Orders, User, Cancellations, Stock, settings);
        }
    }

    private static Order Draft(OrderStatus status = OrderStatus.Open) => new()
    {
        Id = 10, CompanyId = 1, Status = status,
        Lines =
        {
            new OrderLine { Id = 1, Quantity = 2, UnitPrice = 5m, MenuItem = new MenuItem { Name = "Tea" } },
            new OrderLine { Id = 2, Quantity = 1, UnitPrice = 3m, MenuItem = new MenuItem { Name = "Cake" } }
        }
    };

    [Fact]
    public async Task An_open_order_is_cancelled_with_its_reason_and_its_stock_returned()
    {
        var order = Draft();
        var f = new Fixture(order);

        var response = await f.Handler().Handle(new CancelOrderCommand(10, "Müştəri getdi"), default);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.NotNull(order.ClosedAt);
        Assert.Equal("Cancelled", response.Status);
        await f.Cancellations.Received(1).AddAsync(
            Arg.Is<OrderCancellation>(c => c.Reason == "Müştəri getdi" && c.IsWholeOrder && c.OrderId == 10), Arg.Any<CancellationToken>());
        await f.Stock.Received(2).RestoreForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_reason_is_required(string? reason)
    {
        var order = Draft();
        var f = new Fixture(order);

        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(new CancelOrderCommand(10, reason), default));
        Assert.Equal(OrderStatus.Open, order.Status);
        await f.Stock.DidNotReceive().RestoreForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(OrderStatus.InPreparation)]
    [InlineData(OrderStatus.Ready)]
    [InlineData(OrderStatus.Served)]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task An_order_that_reached_the_kitchen_or_is_closed_cannot_be_cancelled(OrderStatus status)
    {
        var f = new Fixture(Draft(status));
        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(new CancelOrderCommand(10, "x"), default));
        await f.Cancellations.DidNotReceive().AddAsync(Arg.Any<OrderCancellation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_bill_that_was_handed_out_locks_the_order()
    {
        var order = Draft();
        order.IsBillLocked = true;
        var f = new Fixture(order);

        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(new CancelOrderCommand(10, "x"), default));
    }

    [Fact]
    public async Task Only_the_assigned_processor_may_cancel()
    {
        var order = Draft();
        order.ProcessedByUserId = 77;
        var f = new Fixture(order, userId: 5);

        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(new CancelOrderCommand(10, "x"), default));
    }

    [Fact]
    public async Task A_missing_order_is_reported()
    {
        var f = new Fixture(null);
        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(new CancelOrderCommand(10, "x"), default));
    }
}

public class OpenShiftTests
{
    private static (OpenShiftCommandHandler Handler, IShiftRepository Repo) Build(CompanySettings? settings = null, Shift? open = null)
    {
        var repo = Substitute.For<IShiftRepository>();
        repo.GetOpenShiftAsync(1, 3, Arg.Any<CancellationToken>()).Returns(open);
        var settingsRepo = Substitute.For<ICompanySettingsRepository>();
        settingsRepo.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(settings);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        user.UserId.Returns(5);
        return (new OpenShiftCommandHandler(repo, settingsRepo, user), repo);
    }

    private static OpenShiftCommand Cmd(decimal cash = 50m) => new(new OpenShiftRequest { RestaurantId = 3, OpeningCashAmount = cash });

    [Fact]
    public async Task A_shift_is_opened_with_the_opening_cash()
    {
        var (handler, repo) = Build();
        var response = await handler.Handle(Cmd(120m), default);

        Assert.True(response.IsOpen);
        Assert.Equal(120m, response.OpeningCashAmount);
        await repo.Received(1).AddAsync(Arg.Is<Shift>(s => s.CompanyId == 1 && s.RestaurantId == 3 && s.OpenedByUserId == 5), Arg.Any<CancellationToken>());
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_branch_cannot_have_two_open_shifts()
    {
        var (handler, repo) = Build(open: new Shift { Id = 9, IsOpen = true });
        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(Cmd(), default));
        await repo.DidNotReceive().AddAsync(Arg.Any<Shift>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_company_with_an_opening_time_does_not_work_with_shifts()
    {
        var (handler, repo) = Build(new CompanySettings { OpeningTime = TimeSpan.FromHours(9) });
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd(), default));
        await repo.DidNotReceive().AddAsync(Arg.Any<Shift>(), Arg.Any<CancellationToken>());
    }
}
