using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Access.Dtos.Request;
using Application.StoreMode.Access.Commands.SaveStoreUserAccess;
using Application.StoreMode.Access.Queries.GetStoreUserAccess;
using Application.StoreMode.Cash.Queries.GetMyStoreShift;
using Application.StoreMode.Cash.Queries.GetStoreShifts;
using Application.StoreMode.Customers;
using Application.StoreMode.Customers.Queries.FindStoreCustomer;
using Application.StoreMode.Customers.Queries.GetStoreCustomerStatement;
using Application.StoreMode.Customers.Queries.SearchStoreCustomers;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Stock.Queries.GetStoreSettings;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Store customers (find, search, statement), the branch limits of a user, the store settings and the shift lists.</summary>
public class StoreCustomersAccessSettingsShiftsTests
{
    private const int Company = 1;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreCustomerRepository _customers;
    private readonly StoreTradeRepository _trade;
    private readonly StoreAccessRepository _accessRepo;
    private readonly StoreAccessService _access;
    private readonly StoreBonusExpiryService _expiry;

    public StoreCustomersAccessSettingsShiftsTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _store = new StoreRepository(_db);
        _customers = new StoreCustomerRepository(_db);
        _trade = new StoreTradeRepository(_db);
        _accessRepo = new StoreAccessRepository(_db);
        _access = new StoreAccessService(_accessRepo, _user);
        _expiry = new StoreBonusExpiryService(_customers, _store);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Restaurants.Add(new Restaurant { Id = 3, CompanyId = 2, Name = "Başqa" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A1" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "A2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "K2" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "C001", Name = "Əli Məmmədov", Phone = "0501112233", CreditLimit = 200m });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 2, CompanyId = Company, Code = "C002", Name = "Aygün Əliyeva", Phone = "0554445566" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 3, CompanyId = Company, Code = "C003", Name = "Köhnə müştəri", IsActive = false });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 4, CompanyId = 2, Code = "C001", Name = "Başqa", Phone = "0501112233" });
        _db.SaveChanges();
    }

    // ---- customers ----

    private FindStoreCustomerQueryHandler Find() => new(_customers, _trade, _store, _user, _expiry);
    private SearchStoreCustomersQueryHandler Search() => new(_customers, _trade, _store, _user, _expiry);
    private GetStoreCustomerStatementQueryHandler Statement() => new(_customers, _trade, _store, _user, _expiry);

    [Fact]
    public async Task A_customer_is_found_by_code_in_any_case_or_by_exact_phone_inside_the_company()
    {
        Assert.Equal(1, (await Find().Handle(new FindStoreCustomerQuery(" c001 "), default)).Id);
        Assert.Equal(2, (await Find().Handle(new FindStoreCustomerQuery("0554445566"), default)).Id);
        Assert.Equal(1, (await Find().Handle(new FindStoreCustomerQuery("0501112233"), default)).Id);     // not the other company's identical phone
    }

    [Fact]
    public async Task A_part_of_the_name_finds_the_customer_only_when_it_points_to_exactly_one_and_not_to_inactive_ones()
    {
        Assert.Equal(1, (await Find().Handle(new FindStoreCustomerQuery("məmməd"), default)).Id);
        await Assert.ThrowsAsync<NotFoundException>(() => Find().Handle(new FindStoreCustomerQuery("Əli"), default));         // Əli Məmmədov and Aygün Əliyeva
        await Assert.ThrowsAsync<NotFoundException>(() => Find().Handle(new FindStoreCustomerQuery("Köhnə"), default));        // inactive
        await Assert.ThrowsAsync<NotFoundException>(() => Find().Handle(new FindStoreCustomerQuery("yoxdur"), default));
    }

    [Fact]
    public async Task A_found_customer_carries_debt_bonus_credit_left_and_the_percent_they_really_earn()
    {
        (await _store.GetOrCreateSettingsAsync(Company, default)).BonusEarnPercent = 3m;
        _db.StoreLedgerEntries.Add(new StoreLedgerEntry { CompanyId = Company, PartyType = StoreLedgerPartyType.Customer, PartyId = 1, Amount = 150m, Type = StoreLedgerEntryType.CreditSale });
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = Company, StoreCustomerId = 1, Type = StoreBonusEntryType.Earned, Amount = 4m });
        _db.SaveChanges();

        var c = await Find().Handle(new FindStoreCustomerQuery("C001"), default);

        Assert.Equal((150m, 4m, 50m, 3m), (c.Debt, c.BonusBalance, c.CreditAvailable, c.BonusPercentShown));
    }

    [Fact]
    public async Task The_personal_bonus_percent_is_shown_but_editable_only_with_the_adjust_permission()
    {
        _db.StoreCustomers.Single(c => c.Id == 1).BonusPercentOverride = 7m;
        _db.SaveChanges();

        var without = await Find().Handle(new FindStoreCustomerQuery("C001"), default);
        _user.HasPermission(AppPermissions.StoreBonusAdjust).Returns(true);
        var with = await Find().Handle(new FindStoreCustomerQuery("C001"), default);

        Assert.Equal((null, 7m), (without.BonusPercentOverride, without.BonusPercentShown));
        Assert.Equal(7m, with.BonusPercentOverride);
    }

    [Fact]
    public async Task Credit_available_never_goes_below_zero_when_the_debt_passes_the_limit()
    {
        _db.StoreLedgerEntries.Add(new StoreLedgerEntry { CompanyId = Company, PartyType = StoreLedgerPartyType.Customer, PartyId = 1, Amount = 350m, Type = StoreLedgerEntryType.CreditSale });
        _db.SaveChanges();

        Assert.Equal(0m, (await Find().Handle(new FindStoreCustomerQuery("C001"), default)).CreditAvailable);
    }

    [Fact]
    public async Task Looking_at_a_customer_writes_off_bonus_that_stayed_unused_past_the_expiry_period()
    {
        (await _store.GetOrCreateSettingsAsync(Company, default)).BonusExpiryDays = 30;
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = Company, StoreCustomerId = 1, Type = StoreBonusEntryType.Earned, Amount = 10m, CreatedAtUtc = DateTime.UtcNow.AddDays(-60) });
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = Company, StoreCustomerId = 1, Type = StoreBonusEntryType.Earned, Amount = 5m, CreatedAtUtc = DateTime.UtcNow.AddDays(-2) });
        _db.SaveChanges();

        var c = await Find().Handle(new FindStoreCustomerQuery("C001"), default);

        Assert.Equal(5m, c.BonusBalance);
        Assert.Contains(_db.StoreBonusEntries, e => e.Type == StoreBonusEntryType.Expired && e.Amount == -10m);
    }

    [Fact]
    public async Task The_customer_list_can_put_the_last_added_customer_first()
    {
        var ids = (await Search().Handle(new SearchStoreCustomersQuery(null, true, true), default)).Select(c => c.Id).ToArray();

        Assert.Equal(3, ids.Length);
        Assert.Equal(ids.OrderByDescending(x => x).ToArray(), ids);
    }

    [Fact]
    public async Task The_customer_search_matches_name_code_or_phone_in_any_case_hides_inactive_and_never_crosses_companies()
    {
        Assert.Equal(new[] { 2, 1 }, (await Search().Handle(new SearchStoreCustomersQuery("ƏLİ", false), default)).Select(c => c.Id).OrderBy(x => x == 2 ? 0 : 1).ToArray());
        Assert.Equal(new[] { 1 }, (await Search().Handle(new SearchStoreCustomersQuery("c001", false), default)).Select(c => c.Id).ToArray());
        Assert.Equal(new[] { 2 }, (await Search().Handle(new SearchStoreCustomersQuery("55444", false), default)).Select(c => c.Id).ToArray());
        Assert.Equal(2, (await Search().Handle(new SearchStoreCustomersQuery(null, false), default)).Count);
        Assert.Equal(3, (await Search().Handle(new SearchStoreCustomersQuery(null, true), default)).Count);
    }

    [Fact]
    public async Task The_customer_list_carries_each_customers_debt_and_bonus_balance()
    {
        _db.StoreLedgerEntries.Add(new StoreLedgerEntry { CompanyId = Company, PartyType = StoreLedgerPartyType.Customer, PartyId = 2, Amount = 40m, Type = StoreLedgerEntryType.CreditSale });
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = Company, StoreCustomerId = 2, Type = StoreBonusEntryType.Earned, Amount = 2m });
        _db.SaveChanges();

        var list = await Search().Handle(new SearchStoreCustomersQuery(null, false), default);

        var aygun = list.Single(c => c.Id == 2);
        Assert.Equal((40m, 2m), (aygun.Debt, aygun.BonusBalance));
        Assert.Equal((0m, 0m), (list.Single(c => c.Id == 1).Debt, list.Single(c => c.Id == 1).BonusBalance));
    }

    [Fact]
    public async Task The_customer_statement_runs_the_debt_and_the_bonus_balance_and_lists_the_payments_of_the_period()
    {
        var noon = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7 });
        void Ledger(decimal amount, DateTime at, StoreLedgerEntryType type) =>
            _db.StoreLedgerEntries.Add(new StoreLedgerEntry { CompanyId = Company, PartyType = StoreLedgerPartyType.Customer, PartyId = 1, Amount = amount, EntryDate = at, Type = type });
        Ledger(100m, noon.AddDays(-10), StoreLedgerEntryType.CreditSale);
        Ledger(60m, noon, StoreLedgerEntryType.CreditSale);
        Ledger(-30m, noon.AddHours(2), StoreLedgerEntryType.CustomerPayment);
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = Company, StoreCustomerId = 1, Type = StoreBonusEntryType.Earned, Amount = 4m, CreatedAtUtc = noon.AddDays(-10) });
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = Company, StoreCustomerId = 1, Type = StoreBonusEntryType.Earned, Amount = 1m, CreatedAtUtc = noon });
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { CompanyId = Company, StoreCustomerId = 1, DocumentNo = "CP-1", Amount = 30m, StoreCashShiftId = 1, CreatedAtUtc = noon.AddHours(2) });
        _db.StoreCustomerPayments.Add(new StoreCustomerPayment { CompanyId = Company, StoreCustomerId = 1, DocumentNo = "CP-0", Amount = 5m, StoreCashShiftId = 1, CreatedAtUtc = noon.AddDays(-10), ReversedAtUtc = noon.AddDays(-9), ReverseReason = "səhv" });
        _db.SaveChanges();

        var s = await Statement().Handle(new GetStoreCustomerStatementQuery(1, new DateTime(2026, 11, 15), new DateTime(2026, 11, 15)), default);

        Assert.Equal(new[] { 160m, 130m }, s.DebtEntries.Select(e => e.RunningBalance).ToArray());     // opening 100
        Assert.Equal(new[] { 5m }, s.BonusEntries.Select(e => e.RunningBalance).ToArray());             // opening 4
        Assert.Equal("CP-1", s.Payments.Single().DocumentNo);                                           // the reversed one is outside the period
        Assert.Equal(130m, s.Customer.Debt);
    }

    [Fact]
    public async Task A_statement_of_a_foreign_customer_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Statement().Handle(new GetStoreCustomerStatementQuery(4, null, null), default));
    }

    // ---- user access ----

    private SaveStoreUserAccessCommandHandler SaveAccess() => new(_accessRepo, _store, _user);
    private GetStoreUserAccessQueryHandler GetAccess() => new(_accessRepo, _user);

    [Fact]
    public async Task The_branches_of_a_user_are_replaced_whole_without_repeats()
    {
        await SaveAccess().Handle(new SaveStoreUserAccessCommand(9, new SaveStoreUserAccessRequest { BranchIds = new() { 1, 2, 2 } }), default);
        var saved = await SaveAccess().Handle(new SaveStoreUserAccessCommand(9, new SaveStoreUserAccessRequest { BranchIds = new() { 2 } }), default);

        Assert.Equal(new[] { 2 }, saved.BranchIds.ToArray());
        Assert.Equal(new[] { 2 }, (await GetAccess().Handle(new GetStoreUserAccessQuery(9), default)).BranchIds.ToArray());
    }

    [Fact]
    public async Task An_empty_list_removes_every_limit_and_a_foreign_branch_is_refused_without_changing_anything()
    {
        await SaveAccess().Handle(new SaveStoreUserAccessCommand(9, new SaveStoreUserAccessRequest { BranchIds = new() { 1 } }), default);

        await Assert.ThrowsAsync<BadRequestException>(() => SaveAccess().Handle(
            new SaveStoreUserAccessCommand(9, new SaveStoreUserAccessRequest { BranchIds = new() { 1, 3 } }), default));
        Assert.Equal(new[] { 1 }, (await GetAccess().Handle(new GetStoreUserAccessQuery(9), default)).BranchIds.ToArray());

        await SaveAccess().Handle(new SaveStoreUserAccessCommand(9, new SaveStoreUserAccessRequest { BranchIds = new() }), default);
        Assert.Empty((await GetAccess().Handle(new GetStoreUserAccessQuery(9), default)).BranchIds);
    }

    [Fact]
    public async Task One_users_limits_do_not_change_another_users_or_another_companys()
    {
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = 2, UserId = 9, RestaurantId = 3 });
        _db.SaveChanges();

        await SaveAccess().Handle(new SaveStoreUserAccessCommand(9, new SaveStoreUserAccessRequest { BranchIds = new() { 1 } }), default);
        await SaveAccess().Handle(new SaveStoreUserAccessCommand(10, new SaveStoreUserAccessRequest { BranchIds = new() { 2 } }), default);

        Assert.Equal(new[] { 1 }, (await GetAccess().Handle(new GetStoreUserAccessQuery(9), default)).BranchIds.ToArray());
        Assert.Contains(_db.StoreUserBranches, b => b.CompanyId == 2 && b.RestaurantId == 3);
    }

    // ---- settings ----

    [Fact]
    public async Task The_first_read_of_the_store_settings_creates_the_defaults_and_later_reads_use_that_row()
    {
        var handler = new GetStoreSettingsQueryHandler(_store, _user);

        var first = await handler.Handle(new GetStoreSettingsQuery(), default);
        await handler.Handle(new GetStoreSettingsQuery(), default);

        Assert.Equal((false, 10m, 50m, 80, 50), (first.AllowNegativeStock, first.MaxDiscountPercent, first.BonusMaxPaymentPercent, first.ReceiptWidthMm, first.QuickSlotCount));
        Assert.Single(_db.StoreSettings);
    }

    [Fact]
    public async Task The_settings_shown_are_the_companys_own()
    {
        _db.StoreSettings.Add(new StoreSettings { CompanyId = 2, MaxDiscountPercent = 99m });
        _db.StoreSettings.Add(new StoreSettings { CompanyId = Company, MaxDiscountPercent = 15m, FiscalEnabled = true, ReceiptHeader = "Başlıq" });
        _db.SaveChanges();

        var s = await new GetStoreSettingsQueryHandler(_store, _user).Handle(new GetStoreSettingsQuery(), default);

        Assert.Equal((15m, true, "Başlıq"), (s.MaxDiscountPercent, s.FiscalEnabled, s.ReceiptHeader));
    }

    // ---- shifts ----

    private GetMyStoreShiftQueryHandler My() => new(_store, _customers, _user);
    private GetStoreShiftsQueryHandler Shifts() => new(_store, _customers, _user, _access);

    [Fact]
    public async Task My_shift_is_my_open_one_with_my_name_and_nothing_when_mine_is_closed_or_belongs_to_another()
    {
        Assert.Null(await My().Handle(new GetMyStoreShiftQuery(), default));

        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 8 });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 2, RestaurantId = 2, CashierUserId = 7, Status = StoreShiftStatus.Closed });
        _db.SaveChanges();
        Assert.Null(await My().Handle(new GetMyStoreShiftQuery(), default));

        _db.StoreCashShifts.Add(new StoreCashShift { Id = 3, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7, OpeningCash = 25m });
        _db.SaveChanges();
        var mine = await My().Handle(new GetMyStoreShiftQuery(), default);
        Assert.Equal((3, 25m, "K1"), (mine!.Id, mine.OpeningCash, mine.RegisterName));
    }

    private void SeedShifts()
    {
        var t = new DateTime(2026, 11, 15, 10, 0, 0, DateTimeKind.Utc);
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 7, OpenedAtUtc = t, Status = StoreShiftStatus.Closed });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 2, CompanyId = Company, StoreCashRegisterId = 2, RestaurantId = 2, CashierUserId = 8, OpenedAtUtc = t.AddDays(1), Status = StoreShiftStatus.Closed });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 3, CompanyId = Company, StoreCashRegisterId = 1, RestaurantId = 1, CashierUserId = 8, OpenedAtUtc = t.AddDays(30) });
        _db.SaveChanges();
    }

    [Fact]
    public async Task The_shift_list_filters_by_till_cashier_and_period_newest_first()
    {
        SeedShifts();

        Assert.Equal(new[] { 3, 2, 1 }, (await Shifts().Handle(new GetStoreShiftsQuery(null, null, null), default)).Select(s => s.Id).ToArray());
        Assert.Equal(new[] { 3, 1 }, (await Shifts().Handle(new GetStoreShiftsQuery(1, null, null), default)).Select(s => s.Id).ToArray());
        Assert.Equal(new[] { 3, 2 }, (await Shifts().Handle(new GetStoreShiftsQuery(null, null, null, CashierUserId: 8), default)).Select(s => s.Id).ToArray());
        Assert.Equal(new[] { 2 }, (await Shifts().Handle(new GetStoreShiftsQuery(null, new DateTime(2026, 11, 16), new DateTime(2026, 11, 16)), default)).Select(s => s.Id).ToArray());
    }

    [Fact]
    public async Task A_document_code_finds_that_shift_whatever_the_date_and_a_code_without_digits_finds_nothing()
    {
        SeedShifts();

        var byCode = await Shifts().Handle(new GetStoreShiftsQuery(null, new DateTime(2026, 1, 1), new DateTime(2026, 1, 2), Code: "NV-000002"), default);

        Assert.Equal(new[] { 2 }, byCode.Select(s => s.Id).ToArray());
        Assert.Empty(await Shifts().Handle(new GetStoreShiftsQuery(null, null, null, Code: "NV-"), default));
    }

    [Fact]
    public async Task A_user_limited_to_a_branch_sees_only_that_branchs_shifts()
    {
        SeedShifts();
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 2 });
        _db.SaveChanges();

        var list = await Shifts().Handle(new GetStoreShiftsQuery(null, null, null), default);

        Assert.Equal(new[] { 2 }, list.Select(s => s.Id).ToArray());
    }
}
