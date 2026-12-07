using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Customers;
using Application.StoreMode.Customers.Commands.SaveStoreCustomer;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Commands.SaveStoreSupplier;
using Domain.Constants;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Creating and editing store suppliers and customers (EF InMemory, real handlers).</summary>
public class StoreSupplierAndCustomerSaveTests
{
    private const int Company = 1;

    private readonly AppDbContext _db;
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly SaveStoreSupplierCommandHandler _supplier;
    private readonly SaveStoreCustomerCommandHandler _customer;

    public StoreSupplierAndCustomerSaveTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        _db = new InMemoryAppDbContext(options);

        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _user.HasPermission(Arg.Any<string>()).Returns(true);

        var store = new StoreRepository(_db);
        var trade = new StoreTradeRepository(_db);
        var customers = new StoreCustomerRepository(_db);
        _supplier = new SaveStoreSupplierCommandHandler(trade, _user);
        _customer = new SaveStoreCustomerCommandHandler(customers, trade, store, _user, new StoreBonusExpiryService(customers, store));

        _db.StoreSuppliers.Add(new StoreSupplier { Id = 50, CompanyId = 2, Name = "Foreign" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 50, CompanyId = 2, Code = "X1", Name = "Foreign" });
        _db.SaveChanges();
    }

    private Task<StoreSupplierResponse> SaveSupplier(Action<SaveStoreSupplierRequest>? tweak = null, int? id = null)
    {
        var r = new SaveStoreSupplierRequest { Name = " Təchizatçı ", Phone = " 055 ", Email = "  ", PaymentTermDays = 14 };
        tweak?.Invoke(r);
        return _supplier.Handle(new SaveStoreSupplierCommand(id, r), default);
    }

    private Task<StoreCustomerResponse> SaveCustomer(Action<SaveStoreCustomerRequest>? tweak = null, int? id = null)
    {
        var r = new SaveStoreCustomerRequest { Name = " Əli ", Phone = " 050 ", CreditLimit = 100.005m };
        tweak?.Invoke(r);
        return _customer.Handle(new SaveStoreCustomerCommand(id, r), default);
    }

    // ---- supplier ----

    [Fact]
    public async Task A_supplier_is_created_with_trimmed_fields_and_empty_ones_become_null()
    {
        var r = await SaveSupplier();

        var row = _db.StoreSuppliers.AsNoTracking().Single(s => s.CompanyId == Company);
        Assert.Equal(("Təchizatçı", "055", null, 14, true), (row.Name, row.Phone, row.Email, row.PaymentTermDays, row.IsActive));
        Assert.Equal(0m, r.Balance);
    }

    [Fact]
    public async Task An_opening_balance_becomes_the_first_ledger_entry_of_a_new_supplier_only()
    {
        var r = await SaveSupplier(x => x.OpeningBalance = 120.456m);

        Assert.Equal(120.46m, r.Balance);
        var entry = _db.StoreLedgerEntries.AsNoTracking().Single();
        Assert.Equal((StoreLedgerEntryType.OpeningBalance, StoreLedgerPartyType.Supplier, r.Id), (entry.Type, entry.PartyType, entry.PartyId));

        var again = await SaveSupplier(x => { x.Name = "Renamed"; x.OpeningBalance = 999m; }, id: r.Id);
        Assert.Equal(120.46m, again.Balance);
        Assert.Single(_db.StoreLedgerEntries.AsNoTracking());
    }

    [Fact]
    public async Task A_zero_opening_balance_writes_nothing()
    {
        await SaveSupplier(x => x.OpeningBalance = 0m);

        Assert.Empty(_db.StoreLedgerEntries.AsNoTracking());
    }

    [Fact]
    public async Task Editing_a_supplier_changes_it_and_a_missing_or_foreign_one_is_not_found()
    {
        var r = await SaveSupplier();

        var edited = await SaveSupplier(x => { x.Name = "New"; x.IsActive = false; x.Phone = null; }, id: r.Id);

        Assert.Equal(("New", false, null), (edited.Name, edited.IsActive, edited.Phone));
        await Assert.ThrowsAsync<NotFoundException>(() => SaveSupplier(id: 999));
        await Assert.ThrowsAsync<NotFoundException>(() => SaveSupplier(id: 50));
    }

    [Fact]
    public async Task A_blank_name_or_a_negative_payment_term_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => SaveSupplier(x => x.Name = " "));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveSupplier(x => x.PaymentTermDays = -1));
        Assert.Empty(_db.StoreSuppliers.AsNoTracking().Where(s => s.CompanyId == Company));
    }

    // ---- customer ----

    [Fact]
    public async Task A_customer_without_a_code_gets_a_numbered_one_and_a_rounded_credit_limit()
    {
        var r = await SaveCustomer();

        Assert.Equal(($"C-{r.Id:D6}", "Əli", "050", 100.01m), (r.Code, r.Name, r.Phone, r.CreditLimit));
        Assert.Equal(100.01m, r.CreditAvailable);
    }

    [Fact]
    public async Task An_own_code_is_kept_and_cannot_belong_to_two_customers_but_the_customer_may_keep_its_own()
    {
        var a = await SaveCustomer(x => x.Code = " VIP1 ");
        Assert.Equal("VIP1", a.Code);

        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.Code = "VIP1"));
        var edited = await SaveCustomer(x => { x.Code = "VIP1"; x.Name = "Əli 2"; }, id: a.Id);
        Assert.Equal(("VIP1", "Əli 2"), (edited.Code, edited.Name));
    }

    [Fact]
    public async Task A_code_used_in_another_company_does_not_clash()
    {
        var r = await SaveCustomer(x => x.Code = "X1");

        Assert.Equal("X1", r.Code);
    }

    [Fact]
    public async Task A_blank_name_or_a_negative_credit_limit_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.Name = ""));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.CreditLimit = -1m));
        Assert.Empty(_db.StoreCustomers.AsNoTracking().Where(c => c.CompanyId == Company));
    }

    [Fact]
    public async Task Editing_a_missing_or_foreign_customer_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => SaveCustomer(id: 999));
        await Assert.ThrowsAsync<NotFoundException>(() => SaveCustomer(id: 50));
    }

    [Fact]
    public async Task A_bonus_percent_is_set_with_the_permission_and_must_stay_between_zero_and_a_hundred()
    {
        var r = await SaveCustomer(x => x.BonusPercentOverride = 7.5m);
        Assert.Equal(7.5m, r.BonusPercentShown);
        Assert.Equal(7.5m, _db.StoreCustomers.AsNoTracking().Single(c => c.Id == r.Id).BonusPercentOverride);

        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.BonusPercentOverride = 101m, id: r.Id));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.BonusPercentOverride = -1m, id: r.Id));

        var cleared = await SaveCustomer(x => x.BonusPercentOverride = null, id: r.Id);
        Assert.Null(_db.StoreCustomers.AsNoTracking().Single(c => c.Id == cleared.Id).BonusPercentOverride);
    }

    [Fact]
    public async Task Without_the_bonus_permission_the_percent_cannot_change_but_other_edits_work()
    {
        var r = await SaveCustomer(x => x.BonusPercentOverride = 5m);
        _user.HasPermission(AppPermissions.StoreBonusAdjust).Returns(false);

        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.BonusPercentOverride = 9m, id: r.Id));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveCustomer(x => x.BonusPercentOverride = null, id: r.Id));

        var ok = await SaveCustomer(x => { x.BonusPercentOverride = 5m; x.Name = "Renamed"; }, id: r.Id);   // same percent: no permission needed
        Assert.Equal("Renamed", ok.Name);
        Assert.Equal(5m, _db.StoreCustomers.AsNoTracking().Single(c => c.Id == r.Id).BonusPercentOverride);
    }
}
