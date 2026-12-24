using Application.Common.Interfaces;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Commands.PrintCancellations;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Tests;

/// <summary>"Ləğv çeki": the station that got a product is told when it is cancelled.</summary>
public class PrintCancellationsTests
{
    private const string Kitchen = "10.0.0.1", Bar = "10.0.0.2", Cashier = "10.0.0.9";

    private readonly INetworkPrinterService _network = Substitute.For<INetworkPrinterService>();
    private readonly List<OrderCancellation> _records = new();
    private readonly Order _order = new()
    {
        Id = 1, CompanyId = 1, RestaurantId = 1, OrderNumber = "ORD-1",
        Lines =
        {
            new OrderLine { Id = 10, MenuItemId = 1, Quantity = 2, MenuItem = new MenuItem { Id = 1, Name = "Plov" }, KitchenPrintedAt = DateTime.UtcNow },
            new OrderLine { Id = 11, MenuItemId = 2, Quantity = 1, MenuItem = new MenuItem { Id = 2, Name = "Çay" }, KitchenPrintedAt = DateTime.UtcNow },
            new OrderLine { Id = 12, MenuItemId = 1, Quantity = 5, MenuItem = new MenuItem { Id = 1, Name = "Göndərilməyən" } },
        },
    };

    private PrintOrderCancellationsCommandHandler Handler()
    {
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        var orders = Substitute.For<IOrderRepository>();
        orders.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(_order);
        var records = Substitute.For<IOrderCancellationRepository>();
        records.GetUnprintedAfterKitchenAsync(1, 1, Arg.Any<CancellationToken>())
            .Returns(_ => _records.Where(x => !x.BeforeKitchen && x.PrintedAtUtc == null).ToList());
        var menu = Substitute.For<IMenuItemRepository>();
        menu.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(new MenuItem { Id = 1, PrinterId = 1 });
        menu.GetByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(new MenuItem { Id = 2, PrinterId = 2 });
        var printers = Substitute.For<IPrinterRepository>();
        printers.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(new Printer { Id = 1, Name = "Mətbəx", IpAddress = Kitchen, IsActive = true });
        printers.GetByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(new Printer { Id = 2, Name = "Bar", IpAddress = Bar, IsActive = true });
        printers.GetPrimaryAsync(1, 1, null, Arg.Any<CancellationToken>()).Returns(new Printer { Id = 9, Name = "Kassa", IpAddress = Cashier, IsActive = true });
        return new(records, orders, menu, printers, _network, user, Substitute.For<ICompanySettingsRepository>());
    }

    private void CancelPlov() => _records.Add(OrderCancellations.ForLine(_order, _order.Lines.First(), "Səhv", null, beforeKitchen: false, 7));

    private void Off(string address) =>
        _network.PrintAsync(address, Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>(), Arg.Any<int>())
            .ThrowsAsync(new Exception("off"));

    private Task Got(int times, string address, Func<string, bool> text) =>
        _network.Received(times).PrintAsync(address, Arg.Any<int>(), Arg.Is<string>(s => text(s)), Arg.Any<CancellationToken>(), Arg.Any<PrinterLanguage>(), Arg.Any<int>());

    [Fact]
    public async Task A_cancelled_product_is_told_to_its_own_station_and_the_cashier_once()
    {
        CancelPlov();
        await Handler().Handle(new(1), default);
        await Handler().Handle(new(1), default);
        await Got(1, Kitchen, s => s.Contains("LƏĞV: 2 x Plov"));
        await Got(1, Cashier, s => s.Contains("LƏĞV: 2 x Plov"));
        await Got(0, Bar, _ => true);
    }

    [Fact]
    public async Task A_cancelled_order_tells_every_station_what_it_was_sent()
    {
        _records.Add(OrderCancellations.ForOrder(_order, "Səhv", null, 7));
        await Handler().Handle(new(1), default);
        await Got(1, Kitchen, s => s.Contains("2 x Plov") && !s.Contains("Çay") && !s.Contains("Göndərilməyən"));
        await Got(1, Bar, s => s.Contains("1 x Çay") && !s.Contains("Plov"));
    }

    [Fact]
    public async Task A_slip_the_kitchen_did_not_get_stays_waiting_though_the_cashier_got_theirs()
    {
        CancelPlov();
        Off(Kitchen);
        var result = await Handler().Handle(new(1), default);
        Assert.Null(_records.Single().PrintedAtUtc);
        Assert.Equal(new[] { "Mətbəx" }, result.NotReached);
    }

    [Fact]
    public async Task The_cashiers_printer_being_off_does_not_send_the_kitchen_a_second_slip()
    {
        CancelPlov();
        Off(Cashier);
        var result = await Handler().Handle(new(1), default);
        Assert.Empty(result.NotReached);
        await Handler().Handle(new(1), default);
        await Got(1, Kitchen, _ => true);
    }
}
