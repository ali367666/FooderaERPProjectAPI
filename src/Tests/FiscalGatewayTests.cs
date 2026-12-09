using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Application.Fiscal.Services;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Tests;

/// <summary>Sending receipts and returns to the tax register: a fiscal problem must never throw into the sale, and a return needs a confirmed original.</summary>
public class FiscalGatewayTests
{
    private static readonly FiscalReceipt Receipt = new("D-1", 10m, new List<FiscalReceiptLine>(), new List<FiscalReceiptPayment>());

    private readonly IFiscalDeviceRepository _devices = Substitute.For<IFiscalDeviceRepository>();
    private readonly IFiscalAdapter _custom = Adapter(FiscalDeviceProvider.CustomHttp);

    private static IFiscalAdapter Adapter(FiscalDeviceProvider provider)
    {
        var a = Substitute.For<IFiscalAdapter>();
        a.Provider.Returns(provider);
        a.RegisterSaleAsync(Arg.Any<FiscalDeviceConnection>(), Arg.Any<FiscalReceipt>(), Arg.Any<CancellationToken>())
            .Returns(FiscalResult.Confirmed("R-1"));
        a.RegisterReturnAsync(Arg.Any<FiscalDeviceConnection>(), Arg.Any<FiscalReceipt>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(FiscalResult.Confirmed("R-RET"));
        return a;
    }

    private FiscalGateway Gateway(params IFiscalAdapter[] adapters) =>
        new(adapters, _devices, NullLogger<FiscalGateway>.Instance);

    private void Devices(params FiscalDevice[] devices) =>
        _devices.GetAllByRestaurantAsync(1, 5, Arg.Any<CancellationToken>()).Returns(devices.ToList());

    private static FiscalDevice Device(int id, FiscalDeviceProvider provider, bool active = true) =>
        new() { Id = id, Name = $"D{id}", Provider = provider, IsActive = active, ConnectionInfo = "http://x" };

    [Fact]
    public async Task A_branch_without_an_active_device_gets_a_not_supported_answer_and_nothing_is_sent()
    {
        Devices(Device(1, FiscalDeviceProvider.CustomHttp, active: false));

        var result = await Gateway(_custom).RegisterSaleAsync(1, 5, Receipt, default);

        Assert.Equal(StoreFiscalStatus.NotSupported, result.Status);
        await _custom.DidNotReceiveWithAnyArgs().RegisterSaleAsync(default!, default!, default);
    }

    [Fact]
    public async Task A_brand_without_an_adapter_is_not_supported_and_names_the_brand()
    {
        Devices(Device(1, FiscalDeviceProvider.TotalOmitech));

        var result = await Gateway(_custom).RegisterSaleAsync(1, 5, Receipt, default);

        Assert.Equal(StoreFiscalStatus.NotSupported, result.Status);
        Assert.Contains("Total/Omitech", result.Error);
    }

    [Fact]
    public async Task The_first_active_device_that_can_be_talked_to_is_used_skipping_an_old_one()
    {
        Devices(Device(2, FiscalDeviceProvider.CustomHttp), Device(1, FiscalDeviceProvider.TotalOmitech));

        var result = await Gateway(_custom).RegisterSaleAsync(1, 5, Receipt, default);

        Assert.True(result.IsConfirmed);
        await _custom.Received(1).RegisterSaleAsync(Arg.Is<FiscalDeviceConnection>(c => c.DeviceId == 2), Receipt, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_device_that_throws_gives_a_failed_answer_instead_of_an_exception()
    {
        Devices(Device(1, FiscalDeviceProvider.CustomHttp));
        _custom.RegisterSaleAsync(default!, default!, default).ReturnsForAnyArgs<Task<FiscalResult>>(_ => throw new TimeoutException("cihaz cavab vermir"));

        var result = await Gateway(_custom).RegisterSaleAsync(1, 5, Receipt, default);

        Assert.Equal(StoreFiscalStatus.Failed, result.Status);
        Assert.Equal("cihaz cavab vermir", result.Error);
    }

    [Fact]
    public async Task A_failing_device_list_also_gives_a_failed_answer()
    {
        _devices.GetAllByRestaurantAsync(1, 5, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("baza"));

        var result = await Gateway(_custom).RegisterReturnAsync(1, 5, Receipt, "R-0", default);

        Assert.Equal(StoreFiscalStatus.Failed, result.Status);
    }

    [Fact]
    public async Task A_return_carries_the_original_receipt_number_to_the_device()
    {
        Devices(Device(1, FiscalDeviceProvider.CustomHttp));

        var result = await Gateway(_custom).RegisterReturnAsync(1, 5, Receipt, "R-ORIG", default);

        Assert.Equal("R-RET", result.ReceiptNo);
        await _custom.Received(1).RegisterReturnAsync(Arg.Any<FiscalDeviceConnection>(), Receipt, "R-ORIG", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_connection_check_finds_its_adapter_or_says_not_supported()
    {
        _custom.CheckConnectionAsync(default!, default).ReturnsForAnyArgs(FiscalResult.Confirmed(null));

        Assert.True((await Gateway(_custom).CheckConnectionAsync(Device(1, FiscalDeviceProvider.CustomHttp), default)).IsConfirmed);
        Assert.Equal(StoreFiscalStatus.NotSupported,
            (await Gateway(_custom).CheckConnectionAsync(Device(2, FiscalDeviceProvider.TotalOmitech), default)).Status);
    }

    // ---- ReturnFiscalService ----

    private readonly IFiscalReturnRepository _returns = Substitute.For<IFiscalReturnRepository>();
    private readonly IFiscalGateway _gateway = Substitute.For<IFiscalGateway>();

    private ReturnFiscalService Service() => new(_returns, _gateway, NullLogger<ReturnFiscalService>.Instance);

    private static StoreSaleReturn StoreReturn(StoreFiscalStatus originalStatus, bool fiscal = true) => new()
    {
        Id = 1, CompanyId = 1, RestaurantId = 5, DocumentNo = "QAY-1", TotalAmount = 30m, RefundAmount = 20m, DebtCreditAmount = 10m,
        StoreSale = new StoreSale { IsFiscal = fiscal, FiscalStatus = originalStatus, FiscalReceiptNo = "R-ORIG" },
        Lines = { new StoreSaleReturnLine { ProductName = "Süd", Quantity = 2, UnitAmount = 15m, Amount = 30m, StoreSaleLine = new StoreSaleLine { VatPercent = 18 } } },
    };

    [Fact]
    public async Task A_return_of_a_confirmed_sale_is_sent_with_its_payments_and_the_answer_is_stored()
    {
        var back = StoreReturn(StoreFiscalStatus.Confirmed);
        _returns.GetStoreReturnAsync(1, Arg.Any<CancellationToken>()).Returns(back);
        FiscalReceipt? sent = null;
        _gateway.RegisterReturnAsync(1, 5, Arg.Do<FiscalReceipt>(r => sent = r), "R-ORIG", Arg.Any<CancellationToken>())
            .Returns(FiscalResult.Confirmed("R-RET"));

        var result = await Service().RegisterStoreReturnAsync(1, default);

        Assert.True(result!.IsConfirmed);
        Assert.Equal((StoreFiscalStatus.Confirmed, "R-RET"), (back.FiscalStatus, back.FiscalReceiptNo));
        Assert.Equal(new[] { ("Cash", 20m), ("Debt", 10m) }, sent!.Payments.Select(p => (p.Method, p.Amount)).ToArray());
        await _returns.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_return_of_a_sale_that_never_reached_the_register_is_not_sent_and_says_why()
    {
        var back = StoreReturn(StoreFiscalStatus.Failed);
        _returns.GetStoreReturnAsync(1, Arg.Any<CancellationToken>()).Returns(back);

        var result = await Service().RegisterStoreReturnAsync(1, default);

        Assert.Equal(StoreFiscalStatus.NotSupported, result!.Status);
        Assert.Equal(StoreFiscalStatus.NotSupported, back.FiscalStatus);
        await _gateway.DidNotReceiveWithAnyArgs().RegisterReturnAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task A_repeated_request_a_missing_return_or_a_non_fiscal_sale_does_nothing()
    {
        var handled = StoreReturn(StoreFiscalStatus.Confirmed);
        handled.FiscalStatus = StoreFiscalStatus.Confirmed;
        _returns.GetStoreReturnAsync(1, Arg.Any<CancellationToken>()).Returns(handled);
        _returns.GetStoreReturnAsync(2, Arg.Any<CancellationToken>()).Returns((StoreSaleReturn?)null);
        _returns.GetStoreReturnAsync(3, Arg.Any<CancellationToken>()).Returns(StoreReturn(StoreFiscalStatus.NotRequired, fiscal: false));

        Assert.Null(await Service().RegisterStoreReturnAsync(1, default));
        Assert.Null(await Service().RegisterStoreReturnAsync(2, default));
        Assert.Null(await Service().RegisterStoreReturnAsync(3, default));
        await _gateway.DidNotReceiveWithAnyArgs().RegisterReturnAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task A_long_error_is_cut_to_500_characters()
    {
        var back = StoreReturn(StoreFiscalStatus.Confirmed);
        _returns.GetStoreReturnAsync(1, Arg.Any<CancellationToken>()).Returns(back);
        _gateway.RegisterReturnAsync(default, default, default!, default, default).ReturnsForAnyArgs(FiscalResult.Failed(new string('x', 900)));

        await Service().RegisterStoreReturnAsync(1, default);

        Assert.Equal(500, back.FiscalError!.Length);
    }

    [Fact]
    public async Task A_storage_failure_never_throws_into_the_return()
    {
        _returns.GetStoreReturnAsync(1, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("baza"));

        Assert.Null(await Service().RegisterStoreReturnAsync(1, default));
    }

    [Fact]
    public async Task A_restaurant_return_is_priced_per_unit_and_follows_the_same_rules()
    {
        var back = new SaleReturn
        {
            Id = 7, CompanyId = 1, RestaurantId = 5, ReturnNumber = "RT-7", PaymentMethod = PaymentMethod.Card, TotalAmount = 9m,
            Order = new Order { IsFiscal = true, FiscalStatus = StoreFiscalStatus.Confirmed, FiscalReceiptNo = "R-ORIG" },
            Lines = { new SaleReturnLine { Quantity = 3, Amount = 9m, MenuItem = new MenuItem { Name = "Çay", VatPercent = 18 } },
                      new SaleReturnLine { Quantity = 0, Amount = 0m, MenuItem = new MenuItem { Name = "Boş" } } },
        };
        _returns.GetSaleReturnAsync(7, Arg.Any<CancellationToken>()).Returns(back);
        FiscalReceipt? sent = null;
        _gateway.RegisterReturnAsync(1, 5, Arg.Do<FiscalReceipt>(r => sent = r), "R-ORIG", Arg.Any<CancellationToken>())
            .Returns(FiscalResult.Confirmed("R-RET"));

        await Service().RegisterSaleReturnAsync(7, default);

        Assert.Equal(new[] { 3m, 0m }, sent!.Lines.Select(l => l.UnitPrice).ToArray());   // 9 / 3, and no division by zero
        Assert.Equal(("Card", 9m), (sent.Payments.Single().Method, sent.Payments.Single().Amount));
        Assert.Equal("R-RET", back.FiscalReceiptNo);
    }
}
