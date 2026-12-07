using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Reports.Queries.GetStoreBonusReport;
using Application.StoreMode.Reports.Queries.GetStoreCustomerDebtReport;
using Application.StoreMode.Trade;
using Application.StoreMode.Trade.Queries.GetStoreSupplierDebtReport;
using Application.StoreMode.Trade.Queries.GetStoreSupplierStatement;
using Application.StoreMode.Trade.Queries.GetStoreSuppliers;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Who owes the store and whom the store owes: the customer debt aging, the bonus report and the supplier list, statement and debt report.</summary>
public class StoreLedgerReportsTests
{
    private const int Company = 1;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreReportRepository _reports;
    private readonly StoreTradeRepository _trade;
    private static readonly DateTime Today = DateTime.UtcNow.Date;

    public StoreLedgerReportsTests()
    {
        _user.CompanyId.Returns(Company);
        _user.UserId.Returns(7);
        _reports = new StoreReportRepository(_db);
        _trade = new StoreTradeRepository(_db);

        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "C1", Name = "Əli" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 2, CompanyId = Company, Code = "C2", Name = "Aygün" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 3, CompanyId = 2, Code = "C3", Name = "Başqa" });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 1, CompanyId = Company, Name = "Təchizatçı A", PaymentTermDays = 10 });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 2, CompanyId = Company, Name = "Təchizatçı B" });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 3, CompanyId = Company, Name = "Köhnə", IsActive = false });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = 4, CompanyId = 2, Name = "Başqa" });
        _db.SaveChanges();
    }

    private void Ledger(StoreLedgerPartyType party, int partyId, decimal amount, DateTime date, StoreLedgerEntryType type = StoreLedgerEntryType.CreditSale, int company = Company, string? docNo = null)
    {
        _db.StoreLedgerEntries.Add(new StoreLedgerEntry { CompanyId = company, PartyType = party, PartyId = partyId, Amount = amount, EntryDate = date, Type = type, DocumentNo = docNo });
        _db.SaveChanges();
    }

    // ---- customer debt ----

    private GetStoreCustomerDebtReportQueryHandler Debt() => new(_reports, _user);

    [Fact]
    public async Task A_payment_settles_the_oldest_debt_first_and_what_is_left_is_aged_by_when_it_arose()
    {
        Ledger(StoreLedgerPartyType.Customer, 1, 100m, Today.AddDays(-100));
        Ledger(StoreLedgerPartyType.Customer, 1, 50m, Today.AddDays(-45));
        Ledger(StoreLedgerPartyType.Customer, 1, 30m, Today.AddDays(-5));
        Ledger(StoreLedgerPartyType.Customer, 1, -120m, Today.AddDays(-2), StoreLedgerEntryType.CustomerPayment);   // 100 + 20 of the next

        var row = (await Debt().Handle(new GetStoreCustomerDebtReportQuery(), default)).Customers.Single();

        Assert.Equal(60m, row.Debt);
        Assert.Equal((30m, 30m, 0m, 0m), (row.Age0To30, row.Age31To60, row.Age61To90, row.Age90Plus));
        Assert.Equal(Today.AddDays(-45), row.OldestOpenDate);
        Assert.Equal("Əli", row.CustomerName);
    }

    [Fact]
    public async Task Customers_who_paid_in_full_or_overpaid_are_left_out_and_the_totals_add_up()
    {
        Ledger(StoreLedgerPartyType.Customer, 1, 40m, Today.AddDays(-10));
        Ledger(StoreLedgerPartyType.Customer, 1, -40m, Today.AddDays(-1), StoreLedgerEntryType.CustomerPayment);
        Ledger(StoreLedgerPartyType.Customer, 2, 70m, Today.AddDays(-70));
        Ledger(StoreLedgerPartyType.Customer, 3, 999m, Today.AddDays(-1), company: 2);              // another company
        Ledger(StoreLedgerPartyType.Supplier, 1, 500m, Today.AddDays(-1));                          // a supplier's ledger is not customers

        var report = await Debt().Handle(new GetStoreCustomerDebtReportQuery(), default);

        Assert.Equal("Aygün", report.Customers.Single().CustomerName);
        Assert.Equal((70m, 70m), (report.TotalDebt, report.TotalOver30));
        Assert.Equal(70m, report.Customers[0].Age61To90);
    }

    [Fact]
    public async Task The_customers_with_the_oldest_debt_come_first()
    {
        Ledger(StoreLedgerPartyType.Customer, 1, 500m, Today.AddDays(-3));
        Ledger(StoreLedgerPartyType.Customer, 2, 10m, Today.AddDays(-95));

        var report = await Debt().Handle(new GetStoreCustomerDebtReportQuery(), default);

        Assert.Equal(new[] { "Aygün", "Əli" }, report.Customers.Select(c => c.CustomerName).ToArray());
        Assert.Equal(10m, report.Customers[0].Age90Plus);
    }

    // ---- bonus report ----

    private void Bonus(int customer, StoreBonusEntryType type, decimal amount, DateTime at, int company = Company)
    {
        _db.StoreBonusEntries.Add(new StoreBonusEntry { CompanyId = company, StoreCustomerId = customer, Type = type, Amount = amount, CreatedAtUtc = at });
        _db.SaveChanges();
    }

    private GetStoreBonusReportQueryHandler BonusReport() => new(_reports, _user);

    [Fact]
    public async Task The_bonus_report_splits_the_period_by_kind_and_carries_the_opening_and_closing_balance()
    {
        var noon = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Bonus(1, StoreBonusEntryType.Earned, 10m, noon.AddDays(-30));            // before the period: opening
        Bonus(1, StoreBonusEntryType.Earned, 8m, noon);
        Bonus(1, StoreBonusEntryType.Spent, -5m, noon.AddHours(1));
        Bonus(1, StoreBonusEntryType.Reversal, -2m, noon.AddHours(2));
        Bonus(1, StoreBonusEntryType.Refund, 3m, noon.AddHours(3));
        Bonus(1, StoreBonusEntryType.Adjustment, 1m, noon.AddHours(4));
        Bonus(1, StoreBonusEntryType.Expired, -1m, noon.AddHours(5));

        var report = await BonusReport().Handle(new GetStoreBonusReportQuery(new DateTime(2026, 11, 15), new DateTime(2026, 11, 15)), default);

        var row = report.Customers.Single();
        Assert.Equal((8m, 5m, 2m, 3m, 1m, 1m), (row.Earned, row.Spent, row.Reversed, row.Refunded, row.Adjusted, row.Expired));
        Assert.Equal((10m, 4m, 14m, 14m), (row.Opening, row.Net, row.Closing, row.Current));       // 8−5−2+3+1−1 = 4
        Assert.Equal((12m, 8m), (row.Increase, row.Decrease));
        Assert.Equal((8m, 5m, 2m), (report.TotalEarned, report.TotalSpent, report.TotalReversed));
    }

    [Fact]
    public async Task A_customer_with_only_an_old_balance_and_nothing_in_the_period_is_still_listed_and_other_companies_are_not()
    {
        var noon = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Bonus(2, StoreBonusEntryType.Earned, 6m, noon.AddDays(-60));
        Bonus(3, StoreBonusEntryType.Earned, 99m, noon, company: 2);

        var report = await BonusReport().Handle(new GetStoreBonusReportQuery(new DateTime(2026, 11, 15), new DateTime(2026, 11, 15)), default);

        var row = report.Customers.Single();
        Assert.Equal(("Aygün", 6m, 0m, 6m, 6m), (row.CustomerName, row.Opening, row.Net, row.Closing, row.Current));
        Assert.Equal(0m, report.TotalEarned);
    }

    // ---- suppliers ----

    private GetStoreSuppliersQueryHandler Suppliers() => new(_trade, _user);

    [Fact]
    public async Task The_supplier_list_has_the_balance_of_each_hides_inactive_ones_by_default_and_other_companies_never_show()
    {
        Ledger(StoreLedgerPartyType.Supplier, 1, 300m, Today.AddDays(-5), StoreLedgerEntryType.Purchase);
        Ledger(StoreLedgerPartyType.Supplier, 1, -100m, Today.AddDays(-1), StoreLedgerEntryType.SupplierPayment);

        var active = await Suppliers().Handle(new GetStoreSuppliersQuery(false), default);
        var all = await Suppliers().Handle(new GetStoreSuppliersQuery(true), default);

        Assert.Equal(new[] { "Təchizatçı A", "Təchizatçı B" }, active.Select(s => s.Name).ToArray());
        Assert.Equal(200m, active[0].Balance);
        Assert.Equal(0m, active[1].Balance);
        Assert.Equal(3, all.Count);
    }

    private GetStoreSupplierStatementQueryHandler Statement() => new(_trade, _user);

    [Fact]
    public async Task The_statement_runs_the_balance_from_the_opening_through_every_entry()
    {
        var noon = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Ledger(StoreLedgerPartyType.Supplier, 1, 1000m, noon.AddDays(-20), StoreLedgerEntryType.Purchase, docNo: "P-0");
        Ledger(StoreLedgerPartyType.Supplier, 1, 300m, noon, StoreLedgerEntryType.Purchase, docNo: "P-1");
        Ledger(StoreLedgerPartyType.Supplier, 1, -100m, noon.AddHours(1), StoreLedgerEntryType.SupplierPayment, docNo: "SP-1");
        Ledger(StoreLedgerPartyType.Supplier, 1, 50m, noon.AddDays(20), StoreLedgerEntryType.Purchase, docNo: "P-2");   // after the period

        var statement = await Statement().Handle(new GetStoreSupplierStatementQuery(1, new DateTime(2026, 11, 15), new DateTime(2026, 11, 15)), default);

        Assert.Equal((1000m, 300m, 100m, 1200m), (statement.OpeningBalance, statement.TotalIncrease, statement.TotalDecrease, statement.ClosingBalance));
        Assert.Equal(new[] { 1300m, 1200m }, statement.Entries.Select(e => e.RunningBalance).ToArray());
        Assert.Equal(new[] { "P-1", "SP-1" }, statement.Entries.Select(e => e.DocumentNo).ToArray());
        Assert.Equal(1250m, statement.Supplier.Balance);                          // the supplier's whole balance, not the period's
    }

    [Fact]
    public async Task A_statement_without_dates_is_the_whole_history_from_zero()
    {
        Ledger(StoreLedgerPartyType.Supplier, 1, 80m, Today.AddDays(-50), StoreLedgerEntryType.Purchase);
        Ledger(StoreLedgerPartyType.Supplier, 1, 20m, Today.AddDays(-1), StoreLedgerEntryType.Purchase);

        var statement = await Statement().Handle(new GetStoreSupplierStatementQuery(1, null, null), default);

        Assert.Equal((0m, 100m), (statement.OpeningBalance, statement.ClosingBalance));
        Assert.Equal(2, statement.Entries.Count);
    }

    [Fact]
    public async Task A_statement_of_a_foreign_or_missing_supplier_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Statement().Handle(new GetStoreSupplierStatementQuery(4, null, null), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Statement().Handle(new GetStoreSupplierStatementQuery(99, null, null), default));
    }

    private GetStoreSupplierDebtReportQueryHandler SupplierDebt() => new(_trade, _user, new StorePaymentService(_trade, _user));

    [Fact]
    public async Task The_supplier_debt_report_lists_who_is_owed_who_was_overpaid_and_leaves_out_settled_ones()
    {
        Ledger(StoreLedgerPartyType.Supplier, 1, 300m, Today.AddDays(-5), StoreLedgerEntryType.Adjustment);
        Ledger(StoreLedgerPartyType.Supplier, 2, 100m, Today.AddDays(-5), StoreLedgerEntryType.Adjustment);
        Ledger(StoreLedgerPartyType.Supplier, 2, -130m, Today.AddDays(-1), StoreLedgerEntryType.SupplierPayment);       // overpaid by 30

        var report = await SupplierDebt().Handle(new GetStoreSupplierDebtReportQuery(), default);

        Assert.Equal(new[] { "Təchizatçı A", "Təchizatçı B" }, report.Suppliers.Select(s => s.SupplierName).OrderBy(n => n).ToArray());
        Assert.Equal((300m, 30m), (report.TotalOwed, report.TotalAdvance));
        var b = report.Suppliers.Single(s => s.SupplierName == "Təchizatçı B");
        Assert.Equal((-30m, 30m), (b.Balance, b.Advance));
        Assert.DoesNotContain(report.Suppliers, s => s.SupplierName == "Köhnə");        // nothing owed either way
    }
}
