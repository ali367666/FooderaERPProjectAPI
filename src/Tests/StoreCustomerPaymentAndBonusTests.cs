using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Customers;
using Application.StoreMode.Customers.Commands.AdjustStoreBonus;
using Application.StoreMode.Customers.Commands.CreateStoreCustomerPayment;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using Persistence.UnitOfWork;
using Xunit;

namespace Tests;

/// <summary>Taking a payment towards a customer's debt and adjusting bonus by hand (EF InMemory, real handlers).</summary>
public class StoreCustomerPaymentAndBonusTests
{
    private const int Company = 1, Customer = 1, Register = 1;

    private readonly AppDbContext _db;
    private readonly CreateStoreCustomerPaymentCommandHandler _pay;
    private readonly AdjustStoreBonusCommandHandler _bonus;

    public StoreCustomerPaymentAndBonusTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _db = new InMemoryAppDbContext(options);

        var user = Substitute.For<ICurrentUserService>();
        user.UserId.Returns(7);
        user.CompanyId.Returns(Company);
        user.HasPermission(Arg.Any<string>()).Returns(true);

        var store = new StoreRepository(_db);
        var trade = new StoreTradeRepository(_db);
        var customers = new StoreCustomerRepository(_db);
        var expiry = new StoreBonusExpiryService(customers, store);
        _pay = new CreateStoreCustomerPaymentCommandHandler(customers, trade, store, user, new UnitOfWork(_db), expiry);
        _bonus = new AdjustStoreBonusCommandHandler(customers, trade, store, user, expiry);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = Register, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = Register, RestaurantId = 1, CashierUserId = 7, OpeningCash = 0 });
        _db.StoreCustomers.Add(new StoreCustomer { Id = Customer, CompanyId = Company, Code = "C1", Name = "Əli" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 2, CompanyId = 2, Code = "C2", Name = "Foreign" });
        _db.StoreLedgerEntries.Add(new StoreLedgerEntry
        {
            CompanyId = Company, PartyType = StoreLedgerPartyType.Customer, PartyId = Customer, Type = StoreLedgerEntryType.CreditSale, Amount = 50m, DocumentType = "Sale", DocumentNo = "S-1",
        });
        _db.SaveChanges();
    }

    private Task<decimal> Debt() => new StoreTradeRepository(_db).GetLedgerBalanceAsync(Company, StoreLedgerPartyType.Customer, Customer, default);

    private Task<StoreCustomerStatementResponse> Pay(decimal amount, int customer = Customer, StorePaymentMethod method = StorePaymentMethod.Cash, int? register = null)
        => _pay.Handle(new CreateStoreCustomerPaymentCommand(new CreateStoreCustomerPaymentRequest
        {
            CustomerId = customer, Amount = amount, Method = method, RegisterId = register, Reference = " ref ",
        }), default);

    private Task<StoreCustomerResponse> Bonus(decimal amount, string? reason = "gift", int customer = Customer)
        => _bonus.Handle(new AdjustStoreBonusCommand(new AdjustStoreBonusRequest { CustomerId = customer, Amount = amount, Reason = reason! }), default);

    // ---- payment ----

    [Fact]
    public async Task A_payment_lowers_the_debt_and_is_tied_to_the_open_shift()
    {
        var r = await Pay(20m);

        Assert.Equal(30m, await Debt());
        Assert.Equal(30m, r.Customer.Debt);
        var p = _db.StoreCustomerPayments.AsNoTracking().Single();
        Assert.Equal((20m, StorePaymentMethod.Cash, 1, "ref"), (p.Amount, p.Method, p.StoreCashShiftId, p.Reference));
        Assert.StartsWith("CP-", p.DocumentNo);
        Assert.Single(r.Payments);
    }

    [Fact]
    public async Task The_whole_debt_can_be_paid_by_card_but_not_more_than_it()
    {
        await Pay(50m, method: StorePaymentMethod.Card);
        Assert.Equal(0m, await Debt());

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Pay(0.01m));
        Assert.Contains("borcu", ex.Message);
    }

    [Fact]
    public async Task More_than_the_debt_is_refused_and_nothing_is_written()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(50.01m));

        Assert.Equal(50m, await Debt());
        Assert.Empty(_db.StoreCustomerPayments.AsNoTracking());
    }

    [Fact]
    public async Task A_zero_or_negative_amount_another_method_or_a_foreign_customer_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(0m));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(-5m));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m, method: StorePaymentMethod.Debt));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m, customer: 2));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m, customer: 99));
        Assert.Equal(50m, await Debt());
    }

    [Fact]
    public async Task Without_an_open_shift_no_payment_is_taken()
    {
        _db.StoreCashShifts.Single().Status = StoreShiftStatus.Closed;
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m, register: Register));
        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m, register: 99));
        Assert.Equal(50m, await Debt());
    }

    [Fact]
    public async Task A_payment_at_a_named_register_lands_in_that_registers_open_shift()
    {
        _db.StoreCashShifts.Single().CashierUserId = 99;     // not this user's own shift
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Pay(5m));    // by user: no shift of their own
        await Pay(5m, register: Register);

        Assert.Equal(1, _db.StoreCustomerPayments.AsNoTracking().Single().StoreCashShiftId);
    }

    // ---- bonus ----

    [Fact]
    public async Task A_bonus_adjustment_adds_and_takes_away_bonus()
    {
        var up = await Bonus(10m);
        Assert.Equal(10m, up.BonusBalance);

        var down = await Bonus(-4m, "correction");
        Assert.Equal(6m, down.BonusBalance);
        Assert.All(_db.StoreBonusEntries.AsNoTracking(), e => Assert.Equal(StoreBonusEntryType.Adjustment, e.Type));
    }

    [Fact]
    public async Task The_bonus_balance_cannot_go_below_zero()
    {
        await Bonus(5m);

        await Assert.ThrowsAsync<BadRequestException>(() => Bonus(-5.01m));

        Assert.Equal(5m, (await Bonus(-5m)).BonusBalance + 5m);
    }

    [Fact]
    public async Task A_zero_amount_missing_reason_or_foreign_customer_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus(0m));
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus(0.004m));          // rounds to zero
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus(5m, reason: " "));
        await Assert.ThrowsAsync<BadRequestException>(() => Bonus(5m, customer: 2));
        Assert.Empty(_db.StoreBonusEntries.AsNoTracking());
    }
}
