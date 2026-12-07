using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StockPurchase.Commands.Create;
using Application.StockPurchase.Commands.Update;
using Application.StockPurchase.Dtos.Request;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Purchase = Domain.Entities.WarehouseAndStock.StockPurchase;

namespace Tests;

public class StockPurchaseCreateUpdateTests
{
    private readonly IStockPurchaseRepository _repo = Substitute.For<IStockPurchaseRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StockPurchaseCreateUpdateTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _repo.WarehouseExistsAsync(1, 10, Arg.Any<CancellationToken>()).Returns(true);
        _repo.CounterpartyExistsAsync(1, 20, Arg.Any<CancellationToken>()).Returns(true);
        _repo.CountStockItemsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(c => ((IReadOnlyCollection<int>)c[1]).Count);
    }

    private static StockPurchaseLineRequest Line(int item = 100, decimal qty = 4, decimal price = 2.5m)
        => new() { StockItemId = item, Quantity = qty, UnitPriceForeign = price };

    private Task<Application.Common.Responce.BaseResponse<int>> Create(Action<CreateStockPurchaseRequest>? tweak = null)
    {
        var r = new CreateStockPurchaseRequest
        {
            CounterpartyId = 20, WarehouseId = 10, Currency = PurchaseCurrency.USD, ExchangeRate = 1.7m,
            PurchaseDate = DateTime.UtcNow, SupplierInvoiceNo = " INV-1 ", Lines = { Line(), Line(101, 1, 10m) }
        };
        tweak?.Invoke(r);
        return new CreateStockPurchaseCommandHandler(_repo, _user, _audit, NullLogger<CreateStockPurchaseCommandHandler>.Instance)
            .Handle(new CreateStockPurchaseCommand(r), default);
    }

    private Purchase Draft(StockPurchaseStatus status = StockPurchaseStatus.Draft, int companyId = 1)
    {
        var p = new Purchase { Id = 7, CompanyId = companyId, Status = status, CounterpartyId = 20, WarehouseId = 10, Note = "old", Lines = { new StockPurchaseLine { Id = 1, StockItemId = 100, Quantity = 1 } } };
        _repo.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(p);
        return p;
    }

    private Task<Application.Common.Responce.BaseResponse> Update(Action<UpdateStockPurchaseRequest>? tweak = null, int id = 7)
    {
        var r = new UpdateStockPurchaseRequest
        {
            CounterpartyId = 20, WarehouseId = 10, Currency = PurchaseCurrency.AZN, ExchangeRate = 1m,
            PurchaseDate = DateTime.UtcNow, Note = "new", SupplierInvoiceNo = "  ", Lines = { Line(100, 3, 4m) }
        };
        tweak?.Invoke(r);
        return new UpdateStockPurchaseCommandHandler(_repo, _audit, NullLogger<UpdateStockPurchaseCommandHandler>.Instance, _user)
            .Handle(new UpdateStockPurchaseCommand(id, r), default);
    }

    // ---- create ----

    [Fact]
    public async Task A_purchase_is_created_as_a_draft_with_prices_converted_to_manat_and_a_numbered_document()
    {
        Purchase? saved = null;
        await _repo.AddAsync(Arg.Do<Purchase>(p => { p.Id = 42; saved = p; }), Arg.Any<CancellationToken>());

        var r = await Create();

        Assert.True(r.Success);
        Assert.Equal(42, r.Data);
        Assert.Equal(("SP-000042", StockPurchaseStatus.Draft, 1, 5, "INV-1"), (saved!.DocumentNo, saved.Status, saved.CompanyId, saved.CreatedByUserId, saved.SupplierInvoiceNo));
        Assert.Equal(new[] { 4.25m, 17m }, saved.Lines.Select(l => l.UnitPriceAzn));
        await _repo.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());   // once for the id, once for the document number
    }

    [Theory]
    [InlineData("noLines")]
    [InlineData("zeroQty")]
    [InlineData("negativePrice")]
    [InlineData("zeroRate")]
    [InlineData("future")]
    public async Task Bad_amounts_dates_or_no_lines_are_refused(string problem)
    {
        var r = await Create(x =>
        {
            switch (problem)
            {
                case "noLines": x.Lines.Clear(); break;
                case "zeroQty": x.Lines[0].Quantity = 0; break;
                case "negativePrice": x.Lines[0].UnitPriceForeign = -1; break;
                case "zeroRate": x.ExchangeRate = 0; break;
                case "future": x.PurchaseDate = DateTime.UtcNow.AddDays(3); break;
            }
        });

        Assert.False(r.Success);
        await _repo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task A_warehouse_supplier_or_item_of_another_company_is_refused()
    {
        Assert.False((await Create(x => x.WarehouseId = 99)).Success);
        Assert.False((await Create(x => x.CounterpartyId = 99)).Success);

        _repo.CountStockItemsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(1);   // one of two is not ours
        Assert.False((await Create()).Success);

        await _repo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Without_a_company_nothing_is_created()
    {
        _user.CompanyId.Returns(0);

        Assert.False((await Create()).Success);
    }

    [Fact]
    public async Task The_same_item_on_two_lines_is_counted_once_when_checking_ownership()
    {
        IReadOnlyCollection<int>? asked = null;
        _repo.CountStockItemsAsync(1, Arg.Do<IReadOnlyCollection<int>>(x => asked = x), Arg.Any<CancellationToken>()).Returns(1);

        Assert.True((await Create(x => { x.Lines.Clear(); x.Lines.Add(Line(100)); x.Lines.Add(Line(100, 2)); })).Success);
        Assert.Equal(new[] { 100 }, asked);
    }

    [Fact]
    public async Task A_failing_audit_does_not_undo_the_creation()
    {
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));

        Assert.True((await Create()).Success);
    }

    // ---- update ----

    [Fact]
    public async Task Updating_a_draft_replaces_its_lines_and_records_who_changed_it()
    {
        var p = Draft();

        var r = await Update();

        Assert.True(r.Success);
        Assert.Equal(("new", null, 5), (p.Note, p.SupplierInvoiceNo, p.LastModifiedByUserId));
        Assert.NotNull(p.LastModifiedAtUtc);
        var line = Assert.Single(p.Lines);
        Assert.Equal((100, 3m, 4m), (line.StockItemId, line.Quantity, line.UnitPriceAzn));
        _repo.Received(1).Update(p);
    }

    [Theory]
    [InlineData(StockPurchaseStatus.Pending)]
    [InlineData(StockPurchaseStatus.Approved)]
    public async Task Only_a_draft_can_be_changed(StockPurchaseStatus status)
    {
        var p = Draft(status);

        Assert.False((await Update()).Success);
        Assert.Equal("old", p.Note);
    }

    [Fact]
    public async Task A_missing_purchase_or_one_of_another_company_is_not_found()
    {
        Assert.False((await Update(id: 99)).Success);

        Draft(companyId: 2);
        Assert.False((await Update()).Success);
    }

    [Fact]
    public async Task An_invalid_update_leaves_the_purchase_untouched()
    {
        var p = Draft();

        Assert.False((await Update(x => x.Lines.Clear())).Success);
        Assert.False((await Update(x => x.WarehouseId = 99)).Success);
        Assert.False((await Update(x => x.CounterpartyId = 99)).Success);

        Assert.Equal("old", p.Note);
        Assert.Single(p.Lines);
        await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
