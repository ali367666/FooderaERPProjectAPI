using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Bulk.Commands.CancelStoreBulkDocuments;
using Application.StoreMode.Bulk.Commands.DeleteStoreMarkedItems;
using Application.StoreMode.Bulk.Commands.MarkStoreBulkItems;
using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Dtos.Response;
using Application.StoreMode.Bulk.Models;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Commands.CancelStorePurchase;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreInventory;
using Domain.Constants;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Bulk cancel, mark and delete of store documents and catalog records (repository and mediator replaced).</summary>
public class StoreBulkTests
{
    private readonly IStoreBulkRepository _repo = Substitute.For<IStoreBulkRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();

    public StoreBulkTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(7);
        _user.HasPermission(Arg.Any<string>()).Returns(true);
    }

    private static StoreBulkRecord Rec(StoreBulkObjectType type, int id, bool canCancel = true, string? block = null, bool marked = false)
        => new() { Type = type, Id = id, Title = $"{type}-{id}", CanCancel = canCancel, BlockReason = block, IsMarked = marked };

    private void Found(params StoreBulkRecord[] records)
    {
        foreach (var g in records.GroupBy(r => r.Type))
            _repo.GetAsync(1, g.Key, Arg.Any<IReadOnlyCollection<int>>(), 7, Arg.Any<CancellationToken>())
                .Returns(ci => records.Where(r => r.Type == g.Key && ((IReadOnlyCollection<int>)ci[2]).Contains(r.Id)).ToList());
    }

    private static List<StoreBulkKey> Keys(params (StoreBulkObjectType, int)[] k) => k.Select(x => new StoreBulkKey { Type = x.Item1, Id = x.Item2 }).ToList();

    private Task<List<StoreBulkResultResponse>> Cancel(List<StoreBulkKey> items, string? reason = "mistake")
        => new CancelStoreBulkDocumentsCommandHandler(_repo, _user, _mediator)
            .Handle(new CancelStoreBulkDocumentsCommand(new StoreBulkCancelRequest { Items = items, Reason = reason! }), default);

    private Task<List<StoreBulkResultResponse>> Delete(List<StoreBulkKey> items)
        => new DeleteStoreMarkedItemsCommandHandler(_repo, _identity, _user, NullLogger<DeleteStoreMarkedItemsCommandHandler>.Instance)
            .Handle(new DeleteStoreMarkedItemsCommand(new StoreBulkDeleteRequest { Items = items }), default);

    // ---- selection ----

    [Fact]
    public async Task An_empty_or_oversized_selection_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(new()));
        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(Enumerable.Range(1, 501).Select(i => new StoreBulkKey { Type = StoreBulkObjectType.Sales, Id = i }).ToList()));
    }

    // ---- cancel ----

    [Fact]
    public async Task A_cancel_needs_a_reason()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(Keys((StoreBulkObjectType.Sales, 1)), reason: " "));
    }

    [Fact]
    public async Task Each_document_is_cancelled_with_its_own_command_and_a_failure_does_not_stop_the_rest()
    {
        Found(Rec(StoreBulkObjectType.Purchases, 1), Rec(StoreBulkObjectType.Inventories, 2));
        _mediator.Send(Arg.Any<CancelStorePurchaseCommand>(), Arg.Any<CancellationToken>())
            .Returns<StorePurchaseResponse>(_ => throw new BadRequestException("has a payment"));

        var results = await Cancel(Keys((StoreBulkObjectType.Purchases, 1), (StoreBulkObjectType.Inventories, 2)));

        var purchase = results.Single(r => r.Type == StoreBulkObjectType.Purchases);
        Assert.Equal((false, "has a payment"), (purchase.Success, purchase.Message));
        Assert.True(results.Single(r => r.Type == StoreBulkObjectType.Inventories).Success);
        await _mediator.Received(1).Send(Arg.Is<CancelStoreInventoryCommand>(c => c.Id == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_document_that_cannot_be_cancelled_is_reported_and_not_sent()
    {
        Found(Rec(StoreBulkObjectType.Inventories, 1, canCancel: false));

        var r = Assert.Single(await Cancel(Keys((StoreBulkObjectType.Inventories, 1))));

        Assert.False(r.Success);
        await _mediator.DidNotReceive().Send(Arg.Any<CancelStoreInventoryCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_the_documents_own_cancel_permission_it_is_not_cancelled_but_a_super_admin_may()
    {
        Found(Rec(StoreBulkObjectType.Inventories, 1));
        _user.HasPermission(Arg.Any<string>()).Returns(false);

        var denied = Assert.Single(await Cancel(Keys((StoreBulkObjectType.Inventories, 1))));
        Assert.False(denied.Success);
        Assert.Contains("icazəniz yoxdur", denied.Message);
        await _mediator.DidNotReceive().Send(Arg.Any<CancelStoreInventoryCommand>(), Arg.Any<CancellationToken>());

        _user.IsSuperAdmin.Returns(true);
        Assert.True(Assert.Single(await Cancel(Keys((StoreBulkObjectType.Inventories, 1)))).Success);
    }

    [Fact]
    public async Task The_permission_asked_for_depends_on_the_document_type()
    {
        Found(Rec(StoreBulkObjectType.Sales, 1), Rec(StoreBulkObjectType.Inventories, 2));
        _user.HasPermission(Arg.Any<string>()).Returns(false);
        _user.HasPermission(AppPermissions.StoreInventoryManage).Returns(true);

        var results = await Cancel(Keys((StoreBulkObjectType.Sales, 1), (StoreBulkObjectType.Inventories, 2)));

        Assert.False(results.Single(r => r.Type == StoreBulkObjectType.Sales).Success);
        Assert.True(results.Single(r => r.Type == StoreBulkObjectType.Inventories).Success);
    }

    [Fact]
    public async Task Ids_that_are_not_found_in_the_company_are_left_out()
    {
        Found(Rec(StoreBulkObjectType.Inventories, 1));

        var results = await Cancel(Keys((StoreBulkObjectType.Inventories, 1), (StoreBulkObjectType.Inventories, 777), ((StoreBulkObjectType)999, 1)));

        Assert.Equal(1, Assert.Single(results).Id);
    }

    // ---- mark ----

    [Fact]
    public async Task Marking_stores_the_marks_and_tells_what_will_block_the_deletion_later()
    {
        Found(Rec(StoreBulkObjectType.Customers, 1), Rec(StoreBulkObjectType.Customers, 2, block: "has debt"));

        var results = await new MarkStoreBulkItemsCommandHandler(_repo, _user)
            .Handle(new MarkStoreBulkItemsCommand(new StoreBulkMarkRequest { Mark = true, Items = Keys((StoreBulkObjectType.Customers, 1), (StoreBulkObjectType.Customers, 2)) }), default);

        Assert.All(results, r => Assert.True(r.Success));
        Assert.Equal("has debt", results.Single(r => r.Id == 2).Message);
        Assert.Null(results.Single(r => r.Id == 1).Message);
        await _repo.Received(1).SetMarksAsync(1, Arg.Is<IReadOnlyCollection<StoreBulkKey>>(k => k.Count == 2), true, 7, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Removing_a_mark_gives_no_warning()
    {
        Found(Rec(StoreBulkObjectType.Customers, 2, block: "has debt", marked: true));

        var results = await new MarkStoreBulkItemsCommandHandler(_repo, _user)
            .Handle(new MarkStoreBulkItemsCommand(new StoreBulkMarkRequest { Mark = false, Items = Keys((StoreBulkObjectType.Customers, 2)) }), default);

        Assert.Null(Assert.Single(results).Message);
        await _repo.Received(1).SetMarksAsync(1, Arg.Any<IReadOnlyCollection<StoreBulkKey>>(), false, 7, Arg.Any<CancellationToken>());
    }

    // ---- delete ----

    [Fact]
    public async Task Only_marked_unblocked_records_are_deleted()
    {
        Found(Rec(StoreBulkObjectType.Customers, 1, marked: true), Rec(StoreBulkObjectType.Customers, 2),
              Rec(StoreBulkObjectType.Customers, 3, block: "has debt", marked: true));

        var results = await Delete(Keys((StoreBulkObjectType.Customers, 1), (StoreBulkObjectType.Customers, 2), (StoreBulkObjectType.Customers, 3)));

        Assert.True(results.Single(r => r.Id == 1).Success);
        Assert.Contains("işarələyin", results.Single(r => r.Id == 2).Message);
        Assert.Equal("has debt", results.Single(r => r.Id == 3).Message);
        await _repo.Received(1).DeleteAsync(1, StoreBulkObjectType.Customers, 1, Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().DeleteAsync(1, StoreBulkObjectType.Customers, 2, Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().DeleteAsync(1, StoreBulkObjectType.Customers, 3, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_delete_is_reported_as_in_use_and_the_others_continue()
    {
        Found(Rec(StoreBulkObjectType.Customers, 1, marked: true), Rec(StoreBulkObjectType.Customers, 2, marked: true));
        _repo.DeleteAsync(1, StoreBulkObjectType.Customers, 1, Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("fk"));

        var results = await Delete(Keys((StoreBulkObjectType.Customers, 1), (StoreBulkObjectType.Customers, 2)));

        Assert.Contains("istifadə olunur", results.Single(r => r.Id == 1).Message);
        Assert.True(results.Single(r => r.Id == 2).Success);
    }

    [Fact]
    public async Task Users_go_through_the_identity_service_and_their_mark_is_cleared_after_success()
    {
        Found(Rec(StoreBulkObjectType.Users, 5, marked: true), Rec(StoreBulkObjectType.Users, 6, marked: true));
        _identity.DeleteUserAsync(5, Arg.Any<CancellationToken>()).Returns((true, (string?)null));
        _identity.DeleteUserAsync(6, Arg.Any<CancellationToken>()).Returns((false, "owner"));

        var results = await Delete(Keys((StoreBulkObjectType.Users, 5), (StoreBulkObjectType.Users, 6)));

        Assert.True(results.Single(r => r.Id == 5).Success);
        Assert.Equal((false, "owner"), (results.Single(r => r.Id == 6).Success, results.Single(r => r.Id == 6).Message));
        await _repo.DidNotReceive().DeleteAsync(1, StoreBulkObjectType.Users, Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _repo.Received(1).SetMarksAsync(1, Arg.Is<IReadOnlyCollection<StoreBulkKey>>(k => k.Single().Id == 5), false, 7, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Documents_are_deleted_before_catalog_records()
    {
        Found(Rec(StoreBulkObjectType.Customers, 1, marked: true), Rec(StoreBulkObjectType.Sales, 9, marked: true));
        var order = new List<StoreBulkObjectType>();
        _repo.DeleteAsync(Arg.Any<int>(), Arg.Any<StoreBulkObjectType>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ci => { order.Add((StoreBulkObjectType)ci[1]); return Task.CompletedTask; });

        await Delete(Keys((StoreBulkObjectType.Customers, 1), (StoreBulkObjectType.Sales, 9)));

        Assert.Equal(new[] { StoreBulkObjectType.Sales, StoreBulkObjectType.Customers }, order);
    }

}
