using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StockPurchase.Dtos.Response;
using Application.StockPurchase.Queries.DebtReport;
using Application.StockPurchase.Queries.GetAll;
using Application.StockPurchase.Queries.GetById;
using Application.StockPurchase.Queries.GetStockPurchaseCards;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using NSubstitute;
using Xunit;
using Purchase = Domain.Entities.WarehouseAndStock.StockPurchase;

namespace Tests;

/// <summary>
/// The purchase screens and the debt report. The figures all come from one mapper (total, returned, paid, still owed, overpaid), so what
/// matters here is which purchases are counted and that the sums agree with the rows.
/// </summary>
public class StockPurchaseReportTests
{
    private readonly IStockPurchaseRepository _repo = Substitute.For<IStockPurchaseRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly List<Purchase> _all = new();

    public StockPurchaseReportTests()
    {
        _user.CompanyId.Returns(1);
        _repo.GetAllAsync(Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(ci =>
        {
            var company = ci.Arg<int?>();
            return _all.Where(p => company == null || p.CompanyId == company).ToList();
        });
        _repo.GetUserNamesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, string> { [8] = "Aygün" });
    }

    private Purchase Add(int id, StockPurchaseStatus status, decimal qty = 10, decimal price = 3m, decimal paid = 0, int counterparty = 1,
        int companyId = 1, DateTime? date = null, decimal returnedQty = 0)
    {
        var purchase = new Purchase
        {
            Id = id, CompanyId = companyId, DocumentNo = $"P-{id}", Status = status, PaidAmountAzn = paid, CounterpartyId = counterparty,
            Counterparty = new Counterparty { Id = counterparty, Name = $"Təchizatçı {counterparty}" },
            CreatedByUserId = 8, PurchaseDate = date ?? new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc),
            Lines = { new StockPurchaseLine { Id = id * 10, StockItemId = 7, StockItem = new StockItem { Id = 7, Name = "Un" }, Quantity = qty, UnitPriceAzn = price } },
        };
        if (returnedQty > 0)
            purchase.Returns.Add(new StockPurchaseReturn { Lines = { new StockPurchaseReturnLine { StockPurchaseLineId = id * 10, StockItemId = 7, Quantity = returnedQty, UnitPriceAzn = price } } });
        _all.Add(purchase);
        return purchase;
    }

    // ---- the list ----

    [Fact]
    public async Task A_company_user_sees_only_their_own_purchases_whatever_company_they_ask_for()
    {
        Add(1, StockPurchaseStatus.Draft);
        Add(2, StockPurchaseStatus.Completed, companyId: 2);
        _user.IsSuperAdmin.Returns(false);

        var result = await new GetAllStockPurchasesQueryHandler(_repo, _user).Handle(new GetAllStockPurchasesQuery(CompanyId: 2), default);

        Assert.True(result.Success);
        Assert.Equal(new[] { 1 }, result.Data!.Select(p => p.Id).ToArray());
    }

    [Fact]
    public async Task The_super_admin_can_pick_one_company_or_see_them_all()
    {
        Add(1, StockPurchaseStatus.Draft);
        Add(2, StockPurchaseStatus.Completed, companyId: 2);
        _user.IsSuperAdmin.Returns(true);
        var handler = new GetAllStockPurchasesQueryHandler(_repo, _user);

        Assert.Equal(new[] { 2 }, (await handler.Handle(new GetAllStockPurchasesQuery(CompanyId: 2), default)).Data!.Select(p => p.Id).ToArray());
        Assert.Equal(2, (await handler.Handle(new GetAllStockPurchasesQuery(), default)).Data!.Count);
        Assert.Equal(2, (await handler.Handle(new GetAllStockPurchasesQuery(CompanyId: 0), default)).Data!.Count);
    }

    [Fact]
    public async Task The_list_shows_the_figures_with_returns_and_the_creators_name()
    {
        Add(1, StockPurchaseStatus.Completed, qty: 10, price: 3m, paid: 6m, returnedQty: 2m);   // 30 - 6 returned = 24, paid 6, owes 18

        var row = (await new GetAllStockPurchasesQueryHandler(_repo, _user).Handle(new GetAllStockPurchasesQuery(), default)).Data!.Single();

        Assert.Equal((30m, 6m, 24m, 6m, 18m), (row.TotalAzn, row.ReturnedAzn, row.NetTotalAzn, row.PaidAmountAzn, row.RemainingAzn));
        Assert.Equal("Aygün", row.CreatedByUserName);
        Assert.Equal(8m, row.Lines.Single().ReturnableQuantity);
    }

    // ---- one purchase ----

    [Fact]
    public async Task One_purchase_is_found_for_its_company_and_not_for_another()
    {
        var purchase = Add(1, StockPurchaseStatus.Completed);
        _repo.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(purchase);
        var handler = new GetStockPurchaseByIdQueryHandler(_repo, _user);

        Assert.True((await handler.Handle(new GetStockPurchaseByIdQuery(1), default)).Success);

        purchase.CompanyId = 2;
        Assert.False((await handler.Handle(new GetStockPurchaseByIdQuery(1), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await handler.Handle(new GetStockPurchaseByIdQuery(1), default)).Success);
        Assert.False((await handler.Handle(new GetStockPurchaseByIdQuery(404), default)).Success);
    }

    // ---- the cards ----

    [Fact]
    public async Task The_cards_add_up_the_approved_purchases_and_count_what_is_still_open()
    {
        Add(1, StockPurchaseStatus.Completed, qty: 10, price: 3m, paid: 30m);                   // fully paid
        Add(2, StockPurchaseStatus.Completed, qty: 10, price: 3m, paid: 10m, returnedQty: 2m);  // net 24, paid 10, owes 14
        Add(3, StockPurchaseStatus.Draft);
        Add(4, StockPurchaseStatus.Pending);
        Add(5, StockPurchaseStatus.Cancelled, paid: 5m);
        Add(6, StockPurchaseStatus.Completed, companyId: 2, paid: 0m);

        var cards = await new GetStockPurchaseCardsQueryHandler(_repo, _user).Handle(new GetStockPurchaseCardsQuery(), default);

        Assert.Equal(54m, cards.TotalAzn);      // 30 + 24
        Assert.Equal(40m, cards.PaidAzn);
        Assert.Equal(14m, cards.DebtAzn);
        Assert.Equal(3, cards.OpenCount);       // a draft, a pending one and the one that still owes
    }

    // ---- the debt report ----

    private Task<StockPurchaseDebtReportResponse> Report(DateTime? from = null, DateTime? to = null, int? counterparty = null, bool onlyOpen = false) =>
        new GetStockPurchaseDebtReportQueryHandler(_repo, _user).Handle(new GetStockPurchaseDebtReportQuery(from, to, counterparty, onlyOpen), default);

    [Fact]
    public async Task The_report_counts_only_approved_purchases_of_the_company_and_the_totals_match_the_rows()
    {
        Add(1, StockPurchaseStatus.Completed, qty: 10, price: 3m, paid: 12m);       // owes 18
        Add(2, StockPurchaseStatus.Completed, qty: 4, price: 5m, paid: 25m);        // total 20, overpaid 5
        Add(3, StockPurchaseStatus.Draft);
        Add(4, StockPurchaseStatus.Cancelled);
        Add(5, StockPurchaseStatus.Completed, companyId: 2);

        var report = await Report();

        Assert.Equal(new[] { 1, 2 }, report.Purchases.Select(p => p.PurchaseId).OrderBy(x => x).ToArray());
        Assert.Equal((50m, 37m, 18m, 5m), (report.TotalAzn, report.PaidAzn, report.RemainingAzn, report.OverpaidAzn));
        Assert.Equal(report.Purchases.Sum(p => p.RemainingAzn), report.RemainingAzn);
    }

    [Fact]
    public async Task The_report_can_hide_what_is_fully_paid_and_filter_by_supplier()
    {
        Add(1, StockPurchaseStatus.Completed, paid: 30m, counterparty: 1);          // settled
        Add(2, StockPurchaseStatus.Completed, paid: 10m, counterparty: 2);          // owes 20
        Add(3, StockPurchaseStatus.Completed, paid: 0m, counterparty: 1);           // owes 30

        var open = await Report(onlyOpen: true);
        var supplierOne = await Report(counterparty: 1);

        Assert.Equal(new[] { 2, 3 }, open.Purchases.Select(p => p.PurchaseId).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { 1, 3 }, supplierOne.Purchases.Select(p => p.PurchaseId).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task The_report_groups_by_supplier_biggest_debt_first()
    {
        Add(1, StockPurchaseStatus.Completed, paid: 0m, counterparty: 1);           // owes 30
        Add(2, StockPurchaseStatus.Completed, paid: 0m, counterparty: 2);           // owes 30
        Add(3, StockPurchaseStatus.Completed, paid: 0m, counterparty: 2);           // owes 30

        var report = await Report();

        Assert.Equal(new[] { 2, 1 }, report.Suppliers.Select(s => s.CounterpartyId).ToArray());
        Assert.Equal((2, 60m), (report.Suppliers[0].PurchaseCount, report.Suppliers[0].RemainingAzn));
    }

    [Fact]
    public async Task The_report_period_keeps_the_purchases_inside_it_and_newest_first()
    {
        Add(1, StockPurchaseStatus.Completed, date: new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc));
        Add(2, StockPurchaseStatus.Completed, date: new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc));
        Add(3, StockPurchaseStatus.Completed, date: new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc));

        var december = await Report(from: new DateTime(2026, 12, 1), to: new DateTime(2026, 12, 31));
        var untilNovember = await Report(to: new DateTime(2026, 11, 30));
        var fromDec15 = await Report(from: new DateTime(2026, 12, 15));

        Assert.Equal(new[] { 3, 2 }, december.Purchases.Select(p => p.PurchaseId).ToArray());
        Assert.Equal(new[] { 1 }, untilNovember.Purchases.Select(p => p.PurchaseId).ToArray());
        Assert.Equal(new[] { 3 }, fromDec15.Purchases.Select(p => p.PurchaseId).ToArray());
    }
}
