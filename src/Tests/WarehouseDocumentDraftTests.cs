using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.WarehouseStock.Commands.CreateDocument;
using Application.WarehouseStock.Commands.PosAdjust;
using Application.WarehouseStock.Commands.UpdateDocument;
using Application.WarehouseStock.Dtos.Request;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

/// <summary>Drafting a warehouse document (create, change) and the POS stock correction. The approval itself is covered elsewhere.</summary>
public class WarehouseDocumentDraftTests
{
    private readonly IWarehouseStockDocumentRepository _documents = Substitute.For<IWarehouseStockDocumentRepository>();
    private readonly IWarehouseRepository _warehouses = Substitute.For<IWarehouseRepository>();
    private readonly IStockItemRepository _items = Substitute.For<IStockItemRepository>();
    private readonly IWarehouseStockRepository _balances = Substitute.For<IWarehouseStockRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public WarehouseDocumentDraftTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _warehouses.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 2, CompanyId = 1, Name = "Mərkəz anbarı" });
        _warehouses.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 3, CompanyId = 2, Name = "Başqa şirkət" });
        _items.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(new StockItem { Id = 7, CompanyId = 1, Name = "Un", Unit = UnitOfMeasure.Kg });
        _items.GetByIdAsync(8, Arg.Any<CancellationToken>()).Returns(new StockItem { Id = 8, CompanyId = 1, Name = "Şəkər", Unit = UnitOfMeasure.Piece });
        _items.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(new StockItem { Id = 9, CompanyId = 2, Name = "Yad", Unit = UnitOfMeasure.Kg });
    }

    private static WarehouseStockDocumentLineRequest L(int item, decimal qty) => new() { StockItemId = item, Quantity = qty };

    // ---- create ----

    private Task<Application.Common.Responce.BaseResponse<int>> Create(int warehouseId, params WarehouseStockDocumentLineRequest[] lines) =>
        new CreateWarehouseStockDocumentCommandHandler(_documents, _warehouses, _items, _audit, NullLogger<CreateWarehouseStockDocumentCommandHandler>.Instance, _user)
            .Handle(new CreateWarehouseStockDocumentCommand(new CreateWarehouseStockDocumentRequest { WarehouseId = warehouseId, Lines = lines.ToList() }), default);

    [Fact]
    public async Task A_document_is_created_as_a_draft_with_its_lines_in_the_items_units_and_a_number_from_its_id()
    {
        WarehouseStockDocument? added = null;
        await _documents.AddAsync(Arg.Do<WarehouseStockDocument>(d => { d.Id = 42; added = d; }), Arg.Any<CancellationToken>());

        var result = await Create(2, L(7, 5m), L(8, 12m));

        Assert.True(result.Success);
        Assert.Equal(42, result.Data);
        Assert.Equal("WSD-000042", added!.DocumentNo);
        Assert.Equal((WarehouseStockDocumentStatus.Draft, 1, 2), (added.Status, added.CompanyId, added.WarehouseId));
        Assert.Equal(new[] { (7, 5m, (int)UnitOfMeasure.Kg), (8, 12m, (int)UnitOfMeasure.Piece) },
            added.Lines.Select(l => (l.StockItemId, l.Quantity, l.UnitId)).ToArray());
        await _documents.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());   // once for the id, once for the number
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.ActionType == "Create" && e.EntityId == "42"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_document_needs_a_warehouse_of_the_users_company_and_at_least_one_line()
    {
        Assert.False((await Create(99, L(7, 1m))).Success);     // missing warehouse
        Assert.False((await Create(3, L(7, 1m))).Success);      // another company's warehouse
        Assert.False((await Create(2)).Success);                // no lines
        await _documents.DidNotReceive().AddAsync(Arg.Any<WarehouseStockDocument>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Lines_must_be_positive_unique_and_of_existing_items_of_the_same_company()
    {
        Assert.False((await Create(2, L(7, 0m))).Success);
        Assert.False((await Create(2, L(7, -1m))).Success);
        Assert.False((await Create(2, L(7, 1m), L(7, 2m))).Success);      // the same item twice
        Assert.False((await Create(2, L(404, 1m))).Success);              // no such item
        Assert.False((await Create(2, L(7, 1m), L(9, 1m))).Success);      // an item of another company
        await _documents.DidNotReceive().AddAsync(Arg.Any<WarehouseStockDocument>(), Arg.Any<CancellationToken>());
    }

    // ---- update ----

    private WarehouseStockDocument Draft(WarehouseStockDocumentStatus status = WarehouseStockDocumentStatus.Draft, int companyId = 1)
    {
        var document = new WarehouseStockDocument
        {
            Id = 42, CompanyId = companyId, WarehouseId = 2, DocumentNo = "WSD-000042", Status = status,
            Lines = { new WarehouseStockLine { Id = 1, CompanyId = companyId, StockItemId = 7, Quantity = 1m, UnitId = 1 } },
        };
        _documents.GetByIdWithLinesAsync(42, Arg.Any<CancellationToken>()).Returns(document);
        return document;
    }

    private Task<Application.Common.Responce.BaseResponse> Update(int warehouseId, params WarehouseStockDocumentLineRequest[] lines) =>
        new UpdateWarehouseStockDocumentCommandHandler(_documents, _warehouses, _items, _audit, NullLogger<UpdateWarehouseStockDocumentCommandHandler>.Instance, _user)
            .Handle(new UpdateWarehouseStockDocumentCommand(42, new UpdateWarehouseStockDocumentRequest { WarehouseId = warehouseId, Lines = lines.ToList() }), default);

    [Fact]
    public async Task Updating_a_draft_replaces_its_lines_and_audits_the_change()
    {
        var document = Draft();

        var result = await Update(2, L(8, 9m));

        Assert.True(result.Success);
        var line = Assert.Single(document.Lines);
        Assert.Equal((8, 9m, (int)UnitOfMeasure.Piece, 42), (line.StockItemId, line.Quantity, line.UnitId, line.WarehouseStockDocumentId));
        _documents.Received(1).Update(document);
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.ActionType == "Update"), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(WarehouseStockDocumentStatus.Approved)]
    public async Task Only_a_draft_can_be_updated(WarehouseStockDocumentStatus status)
    {
        var document = Draft(status);

        Assert.False((await Update(2, L(8, 9m))).Success);
        Assert.Equal(7, document.Lines.Single().StockItemId);
        _documents.DidNotReceive().Update(Arg.Any<WarehouseStockDocument>());
    }

    [Fact]
    public async Task Another_companys_document_is_not_found_and_a_refused_update_leaves_the_lines_alone()
    {
        Draft(companyId: 2);
        Assert.False((await Update(2, L(8, 1m))).Success);

        var document = Draft();
        Assert.False((await Update(99, L(8, 1m))).Success);                  // no such warehouse
        Assert.False((await Update(3, L(8, 1m))).Success);                   // a warehouse of another company
        Assert.False((await Update(2)).Success);                             // no lines
        Assert.False((await Update(2, L(8, 1m), L(8, 2m))).Success);         // duplicates
        Assert.False((await Update(2, L(8, 0m))).Success);                   // zero quantity
        Assert.False((await Update(2, L(9, 1m))).Success);                   // foreign item
        Assert.Equal(7, document.Lines.Single().StockItemId);
        _documents.DidNotReceive().Update(Arg.Any<WarehouseStockDocument>());
    }

    // ---- POS correction ----

    private readonly IStockMovementRepository _movements = Substitute.For<IStockMovementRepository>();

    private Task<Application.Common.Responce.BaseResponse> Adjust(decimal newQuantity, int warehouseId = 2, int itemId = 7) =>
        new PosAdjustWarehouseStockCommandHandler(_balances, _movements, _warehouses, _items, _user, _audit)
            .Handle(new PosAdjustWarehouseStockCommand(new PosAdjustWarehouseStockRequest { WarehouseId = warehouseId, StockItemId = itemId, UnitId = 1, NewQuantity = newQuantity }), default);

    private StockRow ExistingBalance(decimal quantity)
    {
        var row = new StockRow { Id = 3, Quantity = quantity };
        _balances.GetByWarehouseAndStockItemAsync(1, 2, 7, Arg.Any<CancellationToken>()).Returns(row);
        return row;
    }

    [Fact]
    public async Task The_pos_sets_the_quantity_of_an_existing_balance_and_audits_old_and_new()
    {
        var row = ExistingBalance(10m);

        var result = await Adjust(4m);

        Assert.True(result.Success);
        Assert.Equal(4m, row.Quantity);
        await _balances.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.ActionType == "PosAdjust" && e.Message!.Contains("10 -> 4")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_lower_quantity_writes_a_decrease_movement_for_the_difference()
    {
        ExistingBalance(10m);

        await Adjust(4m);

        await _movements.Received(1).AddAsync(
            Arg.Is<StockMovement>(m => m.Type == StockMovementType.AdjustmentOut && m.Quantity == 6m && m.WarehouseId == 2 && m.FromWarehouseId == 2
                && m.ToWarehouseId == null && m.StockItemId == 7 && m.SourceType == StockMovementSourceType.StockAdjustment && m.CompanyId == 1 && m.CreatedByUserId == 5),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_higher_quantity_writes_an_increase_movement_for_the_difference()
    {
        ExistingBalance(4m);

        await Adjust(10m);

        await _movements.Received(1).AddAsync(
            Arg.Is<StockMovement>(m => m.Type == StockMovementType.ManualIn && m.Quantity == 6m && m.ToWarehouseId == 2 && m.FromWarehouseId == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_correction_that_changes_nothing_writes_no_movement()
    {
        ExistingBalance(5m);

        Assert.True((await Adjust(5m)).Success);

        await _movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_no_balance_yet_one_is_created_set_and_the_whole_quantity_is_an_increase()
    {
        var created = new StockRow { Id = 9, Quantity = 0m };
        _balances.GetByWarehouseAndStockItemAsync(1, 2, 7, Arg.Any<CancellationToken>()).Returns((StockRow?)null);
        _balances.GetOrCreateZeroBalanceAsync(1, 2, 7, 1, 5, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(created);

        Assert.True((await Adjust(6m)).Success);

        Assert.Equal(6m, created.Quantity);
        await _movements.Received(1).AddAsync(Arg.Is<StockMovement>(m => m.Type == StockMovementType.ManualIn && m.Quantity == 6m), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_negative_quantity_is_refused_and_a_zero_one_is_allowed()
    {
        var row = ExistingBalance(10m);

        Assert.False((await Adjust(-1m)).Success);
        Assert.Equal(10m, row.Quantity);
        await _balances.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());

        Assert.True((await Adjust(0m)).Success);
        Assert.Equal(0m, row.Quantity);
    }

    [Fact]
    public async Task A_warehouse_or_item_of_another_company_or_a_missing_one_is_refused_and_nothing_is_created()
    {
        Assert.False((await Adjust(1m, warehouseId: 3)).Success);      // another company's warehouse
        Assert.False((await Adjust(1m, warehouseId: 99)).Success);     // no such warehouse
        Assert.False((await Adjust(1m, itemId: 9)).Success);           // another company's item
        Assert.False((await Adjust(1m, itemId: 404)).Success);         // no such item

        await _balances.DidNotReceive().GetOrCreateZeroBalanceAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
        await _balances.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_audit_log_does_not_undo_the_pos_correction()
    {
        var row = ExistingBalance(10m);
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException());

        Assert.True((await Adjust(2m)).Success);
        Assert.Equal(2m, row.Quantity);
    }
}
