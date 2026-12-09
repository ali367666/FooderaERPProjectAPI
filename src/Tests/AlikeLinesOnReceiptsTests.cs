using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Application.Fiscal.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The same dish rung twice is one row with the total on the fiscal receipt too.</summary>
public class AlikeLinesOnReceiptsTests
{
    private static readonly MenuItem Plov = new() { Id = 1, Name = "Plov" };

    private static OrderLine Line(int id, int quantity, decimal price) =>
        new() { Id = id, MenuItemId = 1, MenuItem = Plov, Quantity = quantity, UnitPrice = price, LineTotal = quantity * price };

    private static async Task<FiscalReceipt> Registered(Order order, params OrderPayment[] payments)
    {
        var orders = Substitute.For<IOrderRepository>();
        orders.GetByIdWithLinesAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        var repository = Substitute.For<IOrderPaymentRepository>();
        repository.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payments.ToList());
        var gateway = Substitute.For<IFiscalGateway>();
        FiscalReceipt? sent = null;
        gateway.RegisterSaleAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Do<FiscalReceipt>(r => sent = r), Arg.Any<CancellationToken>())
            .Returns(FiscalResult.Confirmed("F-1"));

        await new RestaurantFiscalService(orders, repository, gateway, NullLogger<RestaurantFiscalService>.Instance)
            .RegisterOrderAsync(order.Id, default);

        return sent!;
    }

    [Fact]
    public async Task A_bill_paid_in_one_go_lists_alike_lines_once_and_another_price_apart()
    {
        var order = new Order { Id = 1, OrderNumber = "O-1", IsPaid = true, IsFiscal = true, TotalAmount = 42 };
        order.Lines.Add(Line(1, 1, 10));
        order.Lines.Add(Line(2, 2, 10));
        order.Lines.Add(Line(3, 1, 12));

        var receipt = await Registered(order);

        Assert.Equal(
            new[] { ("Plov", 3m, 10m, 30m), ("Plov", 1m, 12m, 12m) },
            receipt.Lines.Select(l => (l.Name, l.Quantity, l.UnitPrice, l.Total)).ToArray());
    }

    [Fact]
    public async Task A_part_payment_lists_alike_lines_once()
    {
        var order = new Order { Id = 1, OrderNumber = "O-1" };
        var payment = new OrderPayment { Id = 5, OrderId = 1, Method = PaymentMethod.Cash, Amount = 20, IsFiscal = true, PaidAtUtc = DateTime.UtcNow };
        payment.Lines.Add(new OrderPaymentLine { OrderLine = Line(1, 1, 10), Quantity = 1, Amount = 10 });
        payment.Lines.Add(new OrderPaymentLine { OrderLine = Line(2, 1, 10), Quantity = 1, Amount = 10 });

        var receipt = await Registered(order, payment);

        var row = Assert.Single(receipt.Lines);
        Assert.Equal((2m, 20m), (row.Quantity, row.Total));
    }
}
