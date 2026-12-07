using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StockRequests.Commands.Create;
using Application.StockRequests.Commands.Update;
using Application.StockRequests.Dtos.Request;
using Application.StockRequest.Dtos.Request;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Req = Domain.Entities.WarehouseAndStock.StockRequest;

namespace Tests;

public class StockRequestCreateUpdateTests
{
    private readonly IStockRequestRepository _requests = Substitute.For<IStockRequestRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IWarehouseRepository _warehouses = Substitute.For<IWarehouseRepository>();
    private readonly IStockItemRepository _items = Substitute.For<IStockItemRepository>();
    private readonly IAuthenticatedUserAccessor _accessor = Substitute.For<IAuthenticatedUserAccessor>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StockRequestCreateUpdateTests()
    {
        _user.CompanyId.Returns(1);
        _accessor.ResolveUserIdAsync(Arg.Any<CancellationToken>()).Returns(5);
        _warehouses.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 10, CompanyId = 1 });
        _warehouses.GetByIdAsync(11, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 11, CompanyId = 1 });
        _warehouses.GetByIdAsync(20, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 20, CompanyId = 2 });
        _items.GetByIdAsync(100, Arg.Any<CancellationToken>()).Returns(new StockItem { Id = 100, CompanyId = 1 });
        _items.GetByIdAsync(101, Arg.Any<CancellationToken>()).Returns(new StockItem { Id = 101, CompanyId = 1 });
        _items.GetByIdAsync(200, Arg.Any<CancellationToken>()).Returns(new StockItem { Id = 200, CompanyId = 2 });
    }

    private Task<Application.Common.Responce.BaseResponse<int>> Create(Action<CreateStockRequestRequest>? tweak = null)
    {
        var r = new CreateStockRequestRequest
        {
            CompanyId = 2, RequestingWarehouseId = 10, SupplyingWarehouseId = 11, Note = "urgent",
            Lines = { new CreateStockRequestLineRequest { StockItemId = 100, Quantity = 5 } }
        };
        tweak?.Invoke(r);
        return new CreateStockRequestCommandHandler(_requests, _uow, _audit, _warehouses, _items, _accessor, _notifications,
            NullLogger<CreateStockRequestCommandHandler>.Instance, _user).Handle(new CreateStockRequestCommand(r), default);
    }

    private Req Draft(StockRequestStatus status = StockRequestStatus.Draft)
    {
        var e = new Req
        {
            Id = 7, CompanyId = 1, RequestingWarehouseId = 10, SupplyingWarehouseId = 11, Status = status, Note = "old",
            Lines = { new StockRequestLine { Id = 1, StockItemId = 100, Quantity = 5 }, new StockRequestLine { Id = 2, StockItemId = 101, Quantity = 2 } }
        };
        _requests.GetByIdWithLinesAsync(7, Arg.Any<CancellationToken>()).Returns(e);
        return e;
    }

    private Task<Application.Common.Responce.BaseResponse> Update(Action<UpdateStockRequestRequest>? tweak = null, int id = 7)
    {
        var r = new UpdateStockRequestRequest
        {
            RequestingWarehouseId = 10, SupplyingWarehouseId = 11, Note = "new",
            Lines =
            {
                new UpdateStockRequestLineRequest { Id = 1, StockItemId = 100, Quantity = 9 },
                new UpdateStockRequestLineRequest { StockItemId = 101, Quantity = 3 }
            }
        };
        tweak?.Invoke(r);
        return new UpdateStockRequestCommandHandler(_requests, _uow, _audit, _warehouses, _items,
            NullLogger<UpdateStockRequestCommandHandler>.Instance, _user).Handle(new UpdateStockRequestCommand(id, r), default);
    }

    // ---- create ----

    [Fact]
    public async Task A_request_is_created_as_a_draft_in_the_callers_company_and_the_user_is_told()
    {
        _requests.AddAsync(Arg.Do<Req>(e => e.Id = 42), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var r = await Create();

        Assert.True(r.Success);
        Assert.Equal(42, r.Data);
        await _requests.Received(1).AddAsync(
            Arg.Is<Req>(e => e.CompanyId == 1 && e.Status == StockRequestStatus.Draft && e.RequestedByUserId == 5
                             && e.Lines.Count == 1 && e.Lines.First().CompanyId == 1 && e.Lines.First().Quantity == 5),
            Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _notifications.Received(1).CreateAsync(5, 1, Arg.Any<string>(), Arg.Is<string>(s => s.Contains("SR-00042")), "StockRequest", 42, "StockRequest", 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_same_warehouse_on_both_sides_or_no_lines_is_refused()
    {
        Assert.False((await Create(x => x.SupplyingWarehouseId = 10)).Success);
        Assert.False((await Create(x => x.Lines.Clear())).Success);

        await _requests.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Warehouses_and_items_must_belong_to_the_callers_company()
    {
        Assert.False((await Create(x => x.RequestingWarehouseId = 20)).Success);       // another company's warehouse
        Assert.False((await Create(x => x.SupplyingWarehouseId = 99)).Success);        // no such warehouse
        Assert.False((await Create(x => x.Lines[0].StockItemId = 200)).Success);       // another company's item
        Assert.False((await Create(x => x.Lines[0].StockItemId = 99)).Success);

        await _requests.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task A_failing_notification_or_audit_does_not_undo_the_creation()
    {
        _audit.LogAsync(Arg.Any<Application.Common.Models.AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));
        _notifications.CreateAsync(default, default, default!, default!, default!, default, default, default, default).ReturnsForAnyArgs<Task>(_ => throw new Exception("down"));

        Assert.True((await Create()).Success);
    }

    // ---- update ----

    [Fact]
    public async Task Updating_a_draft_changes_lines_adds_new_ones_and_drops_the_missing()
    {
        var e = Draft();

        var r = await Update();

        Assert.True(r.Success);
        Assert.Equal("new", e.Note);
        Assert.Equal(2, e.Lines.Count);
        Assert.Equal(9, e.Lines.Single(l => l.Id == 1).Quantity);
        Assert.DoesNotContain(e.Lines, l => l.Id == 2);
        var added = e.Lines.Single(l => l.Id == 0);
        Assert.Equal((101, 3m, 1), (added.StockItemId, added.Quantity, added.CompanyId));
        _requests.Received(1).Update(e);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Only_a_draft_of_the_callers_company_can_be_updated()
    {
        Assert.False((await Update(id: 99)).Success);

        var e = Draft(StockRequestStatus.Submitted);
        Assert.False((await Update()).Success);
        Assert.Equal("old", e.Note);

        e.Status = StockRequestStatus.Draft;
        e.CompanyId = 2;
        Assert.False((await Update()).Success);
    }

    [Fact]
    public async Task Update_refuses_the_same_warehouse_no_lines_foreign_references_and_an_unknown_line()
    {
        var e = Draft();

        Assert.False((await Update(x => x.SupplyingWarehouseId = 10)).Success);
        Assert.False((await Update(x => x.Lines.Clear())).Success);
        Assert.False((await Update(x => x.RequestingWarehouseId = 20)).Success);
        Assert.False((await Update(x => x.Lines[1].StockItemId = 200)).Success);
        Assert.False((await Update(x => x.Lines[0].Id = 999)).Success);

        Assert.Equal(("old", 10), (e.Note, e.RequestingWarehouseId));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
