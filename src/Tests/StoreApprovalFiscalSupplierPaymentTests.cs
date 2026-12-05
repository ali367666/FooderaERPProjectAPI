using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StoreMode.Access;
using Application.StoreMode.Approvals;
using Application.StoreMode.Approvals.Commands.CheckStoreApproval;
using Application.StoreMode.Approvals.Dtos.Request;
using Application.StoreMode.Customers;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Fiscal;
using Application.StoreMode.Fiscal.Commands.RetryStoreFiscal;
using Application.StoreMode.Fiscal.Models;
using Application.StoreMode.Notifications;
using Application.StoreMode.Pricing;
using Application.StoreMode.Sales;
using Application.StoreMode.Trade;
using Application.StoreMode.Trade.Commands.CreateStoreSupplierPayment;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.UnitOfWork;
using Xunit;

namespace Tests;

/// <summary>The till's manager approval check, the fiscal retry of a sale and paying a supplier (which purchases the money goes to).</summary>
public class StoreApprovalFiscalSupplierPaymentTests
{
    private const int Company = 1;

    private readonly AppDbContext _db;
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly IStaffCodeResolver _codes = Substitute.For<IStaffCodeResolver>();
    private readonly IStoreFiscalDevice _device = Substitute.For<IStoreFiscalDevice>();
    private readonly StoreRepository _store;
    private readonly StoreTradeRepository _trade;
    private readonly StoreApprovalService _approvals;
    private readonly StoreFiscalService _fiscal;
    private readonly StoreSaleProcessor _processor;

    public StoreApprovalFiscalSupplierPaymentTests()
    {
        _db = new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _user.HasPermission(Arg.Any<string>()).Returns(false);
        _store = new StoreRepository(_db);
        _trade = new StoreTradeRepository(_db);
        var customers = new StoreCustomerRepository(_db);
        var accessRepo = new StoreAccessRepository(_db);
        _approvals = new StoreApprovalService(_user, _identity, _store, _codes);
        _fiscal = new StoreFiscalService(_device, _store, NullLogger<StoreFiscalService>.Instance);
        _processor = new StoreSaleProcessor(_store, customers, _trade, _user, _approvals, new StoreBonusExpiryService(customers, _store), _fiscal,
            new StoreAccessService(accessRepo, _user), new StorePricingService(new StorePricingRepository(_db), accessRepo, _user));

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "Anbar" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7 });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 1, CompanyId = Company, Name = "Təchizatçı" });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 2, CompanyId = Company, Name = "Digər" });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 3, CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();
    }

    // ---- manager approval ----

    private CheckStoreApprovalCommandHandler Check() => new(_approvals, _store);

    [Fact]
    public async Task A_cashier_who_may_remove_lines_needs_no_manager_and_nothing_is_logged()
    {
        _user.HasPermission(AppPermissions.StoreSaleRemoveLine).Returns(true);

        var result = await Check().Handle(new CheckStoreApprovalCommand(new CheckStoreApprovalRequest { Action = "RemoveLine" }), default);

        Assert.Equal((true, false), (result.Approved, result.ByManager));
        Assert.Empty(_db.StoreApprovalLogs);
    }

    [Fact]
    public async Task Without_the_permission_a_missing_approval_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Check().Handle(new CheckStoreApprovalCommand(new CheckStoreApprovalRequest { Action = "RemoveLine" }), default));
        Assert.Empty(_db.StoreApprovalLogs);
    }

    [Theory]
    [InlineData("ClearCart", "CartCleared")]
    [InlineData("RemoveLine", "CartLineRemoved")]
    [InlineData("anything-else", "CartLineRemoved")]
    public async Task A_managers_code_approves_and_the_approval_is_logged_under_the_action(string action, string logged)
    {
        _codes.ResolveAsync(Company, "M1", Arg.Any<CancellationToken>()).Returns(new User { Id = 20 });
        _identity.UserHoldsPermissionAsync(20, Company, AppPermissions.StoreSaleRemoveLine, Arg.Any<CancellationToken>()).Returns(true);

        var result = await Check().Handle(new CheckStoreApprovalCommand(new CheckStoreApprovalRequest
        {
            Action = action, Detail = "Süd", Approval = new StoreApprovalRequest { Code = "M1", Reason = "  səhv  " },
        }), default);

        Assert.Equal((true, true), (result.Approved, result.ByManager));
        var log = Assert.Single(_db.StoreApprovalLogs);
        Assert.Equal((logged, 20, "Süd", "səhv", 7), (log.Action, log.ApprovedByUserId, log.DocumentNo, log.Reason, log.CreatedByUserId));
    }

    [Fact]
    public async Task The_cashier_cannot_approve_their_own_step_with_their_own_code()
    {
        _codes.ResolveAsync(Company, "ME", Arg.Any<CancellationToken>()).Returns(new User { Id = 7 });
        _identity.UserHoldsPermissionAsync(7, Company, AppPermissions.StoreSaleRemoveLine, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAsync<BadRequestException>(() => Check().Handle(new CheckStoreApprovalCommand(new CheckStoreApprovalRequest
        {
            Action = "ClearCart", Approval = new StoreApprovalRequest { Code = "ME" },
        }), default));
        Assert.Empty(_db.StoreApprovalLogs);
    }

    // ---- fiscal retry ----

    private RetryStoreFiscalCommandHandler Retry() => new(_store, _user, _fiscal, _processor);

    private int NewSale(StoreSaleStatus status = StoreSaleStatus.Completed, StoreFiscalStatus fiscal = StoreFiscalStatus.Failed, int company = Company)
    {
        var sale = new StoreSale
        {
            CompanyId = company, DocumentNo = "S-1", RestaurantId = 1, WarehouseId = 1, StoreCashRegisterId = 1, StoreCashShiftId = 1,
            Status = status, FiscalStatus = fiscal, IsFiscal = true, FiscalError = "köhnə xəta", Total = 5m,
        };
        _db.StoreSales.Add(sale);
        _db.SaveChanges();
        return sale.Id;
    }

    [Fact]
    public async Task A_failed_fiscal_sale_is_sent_again_and_confirmed_with_the_receipt_number_and_no_error()
    {
        var id = NewSale();
        _device.RegisterSaleAsync(Arg.Any<StoreSale>(), Arg.Any<CancellationToken>()).Returns(new StoreFiscalResult(true, "FR-77", null));

        var result = await Retry().Handle(new RetryStoreFiscalCommand(id), default);

        Assert.Equal(StoreFiscalStatus.Confirmed, result.FiscalStatus);
        var row = _db.StoreSales.Single();
        Assert.Equal(("FR-77", null), (row.FiscalReceiptNo, row.FiscalError));
    }

    [Fact]
    public async Task A_device_that_fails_again_leaves_the_sale_failed_with_the_reason_and_one_that_throws_never_breaks_the_call()
    {
        var id = NewSale();
        _device.RegisterSaleAsync(Arg.Any<StoreSale>(), Arg.Any<CancellationToken>()).Returns(new StoreFiscalResult(false, null, "kağız bitib"));

        Assert.Equal(StoreFiscalStatus.Failed, (await Retry().Handle(new RetryStoreFiscalCommand(id), default)).FiscalStatus);
        Assert.Equal("kağız bitib", _db.StoreSales.Single().FiscalError);

        _device.RegisterSaleAsync(Arg.Any<StoreSale>(), Arg.Any<CancellationToken>()).Returns<StoreFiscalResult>(_ => throw new InvalidOperationException("əlaqə yoxdur"));
        Assert.Equal(StoreFiscalStatus.Failed, (await Retry().Handle(new RetryStoreFiscalCommand(id), default)).FiscalStatus);
        Assert.Equal("əlaqə yoxdur", _db.StoreSales.Single().FiscalError);
    }

    [Fact]
    public async Task A_device_without_support_marks_the_sale_not_supported()
    {
        var id = NewSale();
        _device.RegisterSaleAsync(Arg.Any<StoreSale>(), Arg.Any<CancellationToken>()).Returns(new StoreFiscalResult(false, null, "yoxdur", Unsupported: true));

        Assert.Equal(StoreFiscalStatus.NotSupported, (await Retry().Handle(new RetryStoreFiscalCommand(id), default)).FiscalStatus);
    }

    [Fact]
    public async Task Only_a_completed_sale_that_is_not_yet_confirmed_can_be_retried_and_a_foreign_sale_is_not_found()
    {
        var cancelled = NewSale(StoreSaleStatus.Cancelled);
        var confirmed = NewSale(fiscal: StoreFiscalStatus.Confirmed);
        var foreign = NewSale(company: 2);

        await Assert.ThrowsAsync<BadRequestException>(() => Retry().Handle(new RetryStoreFiscalCommand(cancelled), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Retry().Handle(new RetryStoreFiscalCommand(confirmed), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Retry().Handle(new RetryStoreFiscalCommand(foreign), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Retry().Handle(new RetryStoreFiscalCommand(999), default));
        await _device.DidNotReceiveWithAnyArgs().RegisterSaleAsync(default!, default);
    }

    // ---- supplier payment ----

    private CreateStoreSupplierPaymentCommandHandler Pay() => new(_trade, _user, new UnitOfWork(_db), new StorePaymentService(_trade, _user));

    private void Purchase(int id, decimal total, int supplier = 1, StorePurchaseStatus status = StorePurchaseStatus.Confirmed, int daysAgo = 0)
    {
        _db.StorePurchases.Add(new StorePurchase
        {
            Id = id, CompanyId = Company, DocumentNo = $"P-{id}", StoreSupplierId = supplier, WarehouseId = 1, Status = status, Total = total,
            PurchaseDate = DateTime.UtcNow.AddDays(-daysAgo),
        });
        _db.SaveChanges();
    }

    private static CreateStoreSupplierPaymentRequest Req(decimal amount, int supplier = 1, StorePaymentMethod method = StorePaymentMethod.Cash, params (int Purchase, decimal Amount)[] allocations)
        => new() { SupplierId = supplier, Amount = amount, Method = method, Allocations = allocations.Select(a => new StorePaymentAllocationRequest { PurchaseId = a.Purchase, Amount = a.Amount }).ToList() };

    [Fact]
    public async Task A_payment_without_a_choice_pays_the_oldest_unpaid_purchases_first()
    {
        Purchase(1, 100m, daysAgo: 20); Purchase(2, 50m, daysAgo: 10); Purchase(3, 80m, daysAgo: 1);

        var payment = await Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(130m)), default);

        Assert.Equal(130m, payment.Amount);
        var allocations = _db.StorePaymentAllocations.OrderBy(a => a.StorePurchaseId).ToList();
        Assert.Equal(new[] { (1, 100m), (2, 30m) }, allocations.Select(a => (a.StorePurchaseId, a.Amount)).ToArray());
    }

    [Fact]
    public async Task A_payment_with_chosen_purchases_pays_exactly_those_amounts()
    {
        Purchase(1, 100m, daysAgo: 20); Purchase(2, 50m, daysAgo: 10);

        await Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(60m, 1, StorePaymentMethod.BankTransfer, (2, 40m))), default);

        var allocation = Assert.Single(_db.StorePaymentAllocations);
        Assert.Equal((2, 40m), (allocation.StorePurchaseId, allocation.Amount));
        Assert.Equal(StorePaymentMethod.BankTransfer, _db.StoreSupplierPayments.Single().Method);
    }

    [Fact]
    public async Task What_is_already_paid_is_not_paid_twice_and_an_overpayment_is_kept_as_advance_without_allocations()
    {
        Purchase(1, 100m);
        await Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(100m)), default);

        await Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(25m)), default);                    // nothing left to pay off

        Assert.Single(_db.StorePaymentAllocations);
        Assert.Equal(2, _db.StoreSupplierPayments.Count());
    }

    [Fact]
    public async Task Bad_payments_are_refused_whole()
    {
        Purchase(1, 100m); Purchase(2, 50m, supplier: 2); Purchase(3, 70m, status: StorePurchaseStatus.Draft);

        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(0m)), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(10m, 1, StorePaymentMethod.Bonus)), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(60m, 1, StorePaymentMethod.Cash, (2, 10m))), default));   // another supplier's purchase
        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(60m, 1, StorePaymentMethod.Cash, (3, 10m))), default));   // not confirmed
        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(200m, 1, StorePaymentMethod.Cash, (1, 150m))), default));  // more than owed
        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(50m, 1, StorePaymentMethod.Cash, (1, 60m))), default));    // more than the payment
        await Assert.ThrowsAsync<BadRequestException>(() => Pay().Handle(new CreateStoreSupplierPaymentCommand(Req(10m, 3)), default));                                       // another company's supplier
        Assert.Empty(_db.StoreSupplierPayments);
        Assert.Empty(_db.StorePaymentAllocations);
    }
}
