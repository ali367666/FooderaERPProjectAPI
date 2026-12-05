using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.WarehouseStock.Commands.ApproveDocument;
using Application.WarehouseStock.Commands.DeleteDocument;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using StockRow = Domain.Entities.WarehouseAndStock.WarehouseStock;

namespace Tests;

public class ApproveWarehouseDocumentTests
{
    private sealed class Fixture
    {
        public IWarehouseStockDocumentRepository Documents = Substitute.For<IWarehouseStockDocumentRepository>();
        public IWarehouseStockRepository Balances = Substitute.For<IWarehouseStockRepository>();
        public IStockMovementRepository Movements = Substitute.For<IStockMovementRepository>();
        public IUnitOfWork Uow = Substitute.For<IUnitOfWork>();
        public IDbContextTransaction Tx = Substitute.For<IDbContextTransaction>();
        public ICurrentUserService User = StockRequestFixtures.User(1);

        public Fixture(WarehouseStockDocument? document)
        {
            Documents.GetByIdWithLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(document);
            Uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Tx);
        }

        public ApproveWarehouseStockDocumentCommandHandler Handler() => new(
            Documents, Balances, Movements, User, Uow, Substitute.For<IAuditLogService>(),
            NullLogger<ApproveWarehouseStockDocumentCommandHandler>.Instance, StockRequestFixtures.Notifier(User));
    }

    private static WarehouseStockDocument Doc(WarehouseStockDocumentStatus status = WarehouseStockDocumentStatus.Draft, int companyId = 1, params (int item, decimal qty)[] lines)
    {
        var d = new WarehouseStockDocument { Id = 4, CompanyId = companyId, WarehouseId = 2, DocumentNo = "D-4", Status = status };
        foreach (var (item, qty) in lines)
            d.Lines.Add(new WarehouseStockLine { StockItemId = item, Quantity = qty, UnitId = 1 });
        return d;
    }

    [Fact]
    public async Task Approving_adds_new_balances_and_tops_up_existing_ones()
    {
        var doc = Doc(lines: new[] { (7, 5m), (8, 3m) });
        var f = new Fixture(doc);
        var existing = new StockRow { Quantity = 10 };
        f.Balances.GetByWarehouseAndStockItemAsync(1, 2, 7, Arg.Any<CancellationToken>()).Returns(existing);
        f.Balances.GetByWarehouseAndStockItemAsync(1, 2, 8, Arg.Any<CancellationToken>()).Returns((StockRow?)null);

        var result = await f.Handler().Handle(new ApproveWarehouseStockDocumentCommand(4), default);

        Assert.True(result.Success);
        Assert.Equal(WarehouseStockDocumentStatus.Approved, doc.Status);
        Assert.Equal(15, existing.Quantity);
        await f.Balances.Received(1).AddAsync(Arg.Is<StockRow>(b => b.StockItemId == 8 && b.Quantity == 3m && b.WarehouseId == 2), Arg.Any<CancellationToken>());
        await f.Movements.Received(2).AddAsync(Arg.Is<StockMovement>(m => m.Type == StockMovementType.StockEntryIn), Arg.Any<CancellationToken>());
        await f.Tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_approved_document_cannot_be_approved_twice()
    {
        var f = new Fixture(Doc(WarehouseStockDocumentStatus.Approved, lines: new[] { (7, 5m) }));

        Assert.False((await f.Handler().Handle(new ApproveWarehouseStockDocumentCommand(4), default)).Success);
        await f.Movements.DidNotReceive().AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_document_without_lines_is_refused()
    {
        var f = new Fixture(Doc());
        Assert.False((await f.Handler().Handle(new ApproveWarehouseStockDocumentCommand(4), default)).Success);
    }

    [Fact]
    public async Task A_missing_document_is_reported()
    {
        var f = new Fixture(null);
        Assert.False((await f.Handler().Handle(new ApproveWarehouseStockDocumentCommand(4), default)).Success);
    }

    [Fact]
    public async Task A_document_of_another_company_cannot_be_approved()
    {
        var doc = Doc(companyId: 2, lines: new[] { (7, 5m) });
        var f = new Fixture(doc);

        Assert.False((await f.Handler().Handle(new ApproveWarehouseStockDocumentCommand(4), default)).Success);
        Assert.Equal(WarehouseStockDocumentStatus.Draft, doc.Status);
        await f.Balances.DidNotReceive().AddAsync(Arg.Any<StockRow>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failure_midway_rolls_everything_back()
    {
        var doc = Doc(lines: new[] { (7, 5m) });
        var f = new Fixture(doc);
        f.Movements.AddAsync(Arg.Any<StockMovement>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Handler().Handle(new ApproveWarehouseStockDocumentCommand(4), default));

        await f.Tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await f.Tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }
}

public class DeleteWarehouseDocumentTests
{
    private static (DeleteWarehouseStockDocumentCommandHandler Handler, IWarehouseStockDocumentRepository Repo) Build(WarehouseStockDocument? doc)
    {
        var repo = Substitute.For<IWarehouseStockDocumentRepository>();
        repo.GetByIdWithLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(doc);
        return (new DeleteWarehouseStockDocumentCommandHandler(repo, Substitute.For<IAuditLogService>(),
            NullLogger<DeleteWarehouseStockDocumentCommandHandler>.Instance, StockRequestFixtures.User(1)), repo);
    }

    [Fact]
    public async Task A_draft_is_deleted()
    {
        var doc = new WarehouseStockDocument { Id = 4, CompanyId = 1, Status = WarehouseStockDocumentStatus.Draft };
        var (handler, repo) = Build(doc);

        Assert.True((await handler.Handle(new DeleteWarehouseStockDocumentCommand(4), default)).Success);
        repo.Received(1).Remove(doc);
    }

    [Fact]
    public async Task An_approved_document_cannot_be_deleted()
    {
        var (handler, repo) = Build(new WarehouseStockDocument { Id = 4, CompanyId = 1, Status = WarehouseStockDocumentStatus.Approved });

        Assert.False((await handler.Handle(new DeleteWarehouseStockDocumentCommand(4), default)).Success);
        repo.DidNotReceive().Remove(Arg.Any<WarehouseStockDocument>());
    }

    [Fact]
    public async Task A_draft_of_another_company_cannot_be_deleted()
    {
        var (handler, repo) = Build(new WarehouseStockDocument { Id = 4, CompanyId = 2, Status = WarehouseStockDocumentStatus.Draft });

        Assert.False((await handler.Handle(new DeleteWarehouseStockDocumentCommand(4), default)).Success);
        repo.DidNotReceive().Remove(Arg.Any<WarehouseStockDocument>());
    }
}
