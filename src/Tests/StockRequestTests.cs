using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Notifications;
using Application.StockRequests.Commands.Approve;
using Application.StockRequests.Commands.Delete;
using Application.StockRequests.Commands.Recall;
using Application.StockRequests.Commands.Reject;
using Application.StockRequests.Commands.Submit;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Request = Domain.Entities.WarehouseAndStock.StockRequest;

namespace Tests;

internal static class StockRequestFixtures
{
    public static Request Req(StockRequestStatus status, int companyId = 1, int from = 2, int to = 3, bool withLine = true)
    {
        var r = new Request { Id = 9, CompanyId = companyId, RequestingWarehouseId = from, SupplyingWarehouseId = to, Status = status, RequestedByUserId = 5 };
        if (withLine)
            r.Lines.Add(new StockRequestLine { StockItem = new StockItem { Name = "Flour" }, Quantity = 4 });
        return r;
    }

    public static ICurrentUserService User(int companyId = 1)
    {
        var user = Substitute.For<ICurrentUserService>();
        user.IsSuperAdmin.Returns(false);
        user.CompanyId.Returns(companyId);
        user.UserId.Returns(5);
        return user;
    }

    public static StockNotifier Notifier(ICurrentUserService user) =>
        new(Substitute.For<IIdentityAdminService>(), Substitute.For<INotificationService>(), user, NullLogger<StockNotifier>.Instance);
}

public class ApproveRejectStockRequestTests
{
    private static (IStockRequestRepository Repo, IUnitOfWork Uow, IEmailService Email, ICurrentUserService User, IWarehouseRepository Warehouses) Deps(Request? entity)
    {
        var repo = Substitute.For<IStockRequestRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(entity);
        return (repo, Substitute.For<IUnitOfWork>(), Substitute.For<IEmailService>(), StockRequestFixtures.User(), Substitute.For<IWarehouseRepository>());
    }

    private static ApproveStockRequestCommandHandler Approve(IStockRequestRepository repo, IUnitOfWork uow, IEmailService email, ICurrentUserService user, IWarehouseRepository wh) =>
        new(repo, wh, uow, Substitute.For<IAuditLogService>(), email, NullLogger<ApproveStockRequestCommandHandler>.Instance, user, StockRequestFixtures.Notifier(user));

    private static RejectStockRequestCommandHandler Reject(IStockRequestRepository repo, IUnitOfWork uow, IEmailService email, ICurrentUserService user, IWarehouseRepository wh) =>
        new(repo, wh, uow, Substitute.For<IAuditLogService>(), email, NullLogger<RejectStockRequestCommandHandler>.Instance, user, StockRequestFixtures.Notifier(user));

    [Fact]
    public async Task A_submitted_request_is_approved()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var (repo, uow, email, user, wh) = Deps(entity);

        var result = await Approve(repo, uow, email, user, wh).Handle(new ApproveStockRequestCommand(9), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Approved, entity.Status);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_requesting_warehouse_gets_an_email_when_it_has_an_address()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var (repo, uow, email, user, wh) = Deps(entity);
        wh.GetByIdWithResponsibleAsync(2, 1, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 2, Name = "Kitchen", ResponsibleEmployee = new Employee { Email = "cook@x.az" } });

        await Approve(repo, uow, email, user, wh).Handle(new ApproveStockRequestCommand(9), default);

        await email.Received(1).SendAsync("cook@x.az", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_email_does_not_undo_the_approval()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var (repo, uow, email, user, wh) = Deps(entity);
        wh.GetByIdWithResponsibleAsync(2, 1, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 2, Name = "K", ResponsibleEmployee = new Employee { Email = "cook@x.az" } });
        email.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("smtp down"));

        var result = await Approve(repo, uow, email, user, wh).Handle(new ApproveStockRequestCommand(9), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Approved, entity.Status);
    }

    [Theory]
    [InlineData(StockRequestStatus.Draft)]
    [InlineData(StockRequestStatus.Approved)]
    [InlineData(StockRequestStatus.Rejected)]
    public async Task Only_a_submitted_request_can_be_approved_or_rejected(StockRequestStatus status)
    {
        var entity = StockRequestFixtures.Req(status);
        var (repo, uow, email, user, wh) = Deps(entity);

        Assert.False((await Approve(repo, uow, email, user, wh).Handle(new ApproveStockRequestCommand(9), default)).Success);
        Assert.False((await Reject(repo, uow, email, user, wh).Handle(new RejectStockRequestCommand(9), default)).Success);
        Assert.Equal(status, entity.Status);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_submitted_request_is_rejected()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var (repo, uow, email, user, wh) = Deps(entity);

        var result = await Reject(repo, uow, email, user, wh).Handle(new RejectStockRequestCommand(9), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Rejected, entity.Status);
    }

    [Fact]
    public async Task A_request_of_another_company_looks_like_it_does_not_exist()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted, companyId: 2);
        var (repo, uow, email, user, wh) = Deps(entity);

        Assert.False((await Approve(repo, uow, email, user, wh).Handle(new ApproveStockRequestCommand(9), default)).Success);
        Assert.False((await Reject(repo, uow, email, user, wh).Handle(new RejectStockRequestCommand(9), default)).Success);
        Assert.Equal(StockRequestStatus.Submitted, entity.Status);
    }
}

public class RecallDeleteStockRequestTests
{
    private static RecallStockRequestCommandHandler Recall(Request? entity, out IStockRequestRepository repo, int companyId = 1)
    {
        repo = Substitute.For<IStockRequestRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(entity);
        return new(repo, Substitute.For<IUnitOfWork>(), Substitute.For<IAuditLogService>(), NullLogger<RecallStockRequestCommandHandler>.Instance, StockRequestFixtures.User(companyId));
    }

    private static DeleteStockRequestCommandHandler Delete(Request? entity, out IStockRequestRepository repo, int companyId = 1)
    {
        repo = Substitute.For<IStockRequestRepository>();
        repo.GetByIdWithLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(entity);
        return new(repo, Substitute.For<IAuditLogService>(), NullLogger<DeleteStockRequestCommandHandler>.Instance, StockRequestFixtures.User(companyId));
    }

    [Fact]
    public async Task A_submitted_request_can_be_recalled_to_draft()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var result = await Recall(entity, out _).Handle(new RecallStockRequestCommand(9), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Draft, entity.Status);
    }

    [Theory]
    [InlineData(StockRequestStatus.Draft)]
    [InlineData(StockRequestStatus.Approved)]
    [InlineData(StockRequestStatus.Rejected)]
    public async Task An_approved_or_closed_request_cannot_be_recalled(StockRequestStatus status)
    {
        var entity = StockRequestFixtures.Req(status);
        Assert.False((await Recall(entity, out _).Handle(new RecallStockRequestCommand(9), default)).Success);
        Assert.Equal(status, entity.Status);
    }

    [Fact]
    public async Task Recalling_another_companys_request_is_refused()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted, companyId: 2);
        Assert.False((await Recall(entity, out _).Handle(new RecallStockRequestCommand(9), default)).Success);
        Assert.Equal(StockRequestStatus.Submitted, entity.Status);
    }

    [Fact]
    public async Task A_draft_can_be_deleted()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft);
        var result = await Delete(entity, out var repo).Handle(new DeleteStockRequestCommand(9), default);

        Assert.True(result.Success);
        await repo.Received(1).DeleteAsync(entity, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(StockRequestStatus.Submitted)]
    [InlineData(StockRequestStatus.Approved)]
    [InlineData(StockRequestStatus.Rejected)]
    public async Task Only_a_draft_can_be_deleted(StockRequestStatus status)
    {
        var entity = StockRequestFixtures.Req(status);
        var result = await Delete(entity, out var repo).Handle(new DeleteStockRequestCommand(9), default);

        Assert.False(result.Success);
        await repo.DidNotReceive().DeleteAsync(Arg.Any<Request>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_draft_of_another_company_cannot_be_deleted()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft, companyId: 2);
        var result = await Delete(entity, out var repo, companyId: 1).Handle(new DeleteStockRequestCommand(9), default);

        Assert.False(result.Success);
        await repo.DidNotReceive().DeleteAsync(Arg.Any<Request>(), Arg.Any<CancellationToken>());
    }
}

public class SubmitStockRequestTests
{
    private static (SubmitStockRequestCommandHandler Handler, IUnitOfWork Uow) Build(Request? entity, int actingUser = 5)
    {
        var repo = Substitute.For<IStockRequestRepository>();
        repo.GetByIdWithLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(entity);
        var uow = Substitute.For<IUnitOfWork>();
        var accessor = Substitute.For<IAuthenticatedUserAccessor>();
        accessor.ResolveUserIdAsync(Arg.Any<CancellationToken>()).Returns(actingUser);
        var handler = new SubmitStockRequestCommandHandler(
            repo, Substitute.For<IWarehouseRepository>(), uow, Substitute.For<IAuditLogService>(), Substitute.For<IEmailService>(),
            Substitute.For<INotificationService>(), accessor, Substitute.For<IMailActionTokenService>(),
            NullLogger<SubmitStockRequestCommandHandler>.Instance, StockRequestFixtures.User(), Substitute.For<IPublicUrlProvider>());
        return (handler, uow);
    }

    [Fact]
    public async Task A_draft_with_lines_is_submitted()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft);
        var (handler, uow) = Build(entity);

        var result = await handler.Handle(new SubmitStockRequestCommand(9), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Submitted, entity.Status);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_acting_user_becomes_the_requester_when_none_was_set()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft);
        entity.RequestedByUserId = null;
        var (handler, _) = Build(entity, actingUser: 42);

        await handler.Handle(new SubmitStockRequestCommand(9), default);

        Assert.Equal(42, entity.RequestedByUserId);
    }

    [Fact]
    public async Task A_request_without_lines_cannot_be_submitted()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft, withLine: false);
        var (handler, uow) = Build(entity);

        Assert.False((await handler.Handle(new SubmitStockRequestCommand(9), default)).Success);
        Assert.Equal(StockRequestStatus.Draft, entity.Status);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_warehouse_cannot_request_from_itself()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft, from: 2, to: 2);
        var (handler, _) = Build(entity);

        Assert.False((await handler.Handle(new SubmitStockRequestCommand(9), default)).Success);
        Assert.Equal(StockRequestStatus.Draft, entity.Status);
    }

    [Theory]
    [InlineData(StockRequestStatus.Submitted)]
    [InlineData(StockRequestStatus.Approved)]
    [InlineData(StockRequestStatus.Rejected)]
    public async Task Only_a_draft_can_be_submitted(StockRequestStatus status)
    {
        var (handler, _) = Build(StockRequestFixtures.Req(status));
        Assert.False((await handler.Handle(new SubmitStockRequestCommand(9), default)).Success);
    }

    [Fact]
    public async Task A_request_of_another_company_is_not_found()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft, companyId: 2);
        var (handler, _) = Build(entity);

        Assert.False((await handler.Handle(new SubmitStockRequestCommand(9), default)).Success);
        Assert.Equal(StockRequestStatus.Draft, entity.Status);
    }

    [Fact]
    public async Task The_mail_links_use_the_configured_public_address_not_a_fixed_one()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Draft);
        var repo = Substitute.For<IStockRequestRepository>();
        repo.GetByIdWithLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(entity);
        var warehouses = Substitute.For<IWarehouseRepository>();
        warehouses.GetByIdWithResponsibleAsync(3, 1, Arg.Any<CancellationToken>())
            .Returns(new Warehouse { Id = 3, Name = "Store", ResponsibleEmployee = new Employee { Email = "boss@x.az" } });
        warehouses.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Warehouse { Id = 2, Name = "Kitchen" });
        var email = Substitute.For<IEmailService>();
        var tokens = Substitute.For<IMailActionTokenService>();
        tokens.GenerateToken(Arg.Any<int>(), Arg.Any<TimeSpan>()).Returns("tok");
        var accessor = Substitute.For<IAuthenticatedUserAccessor>();
        accessor.ResolveUserIdAsync(Arg.Any<CancellationToken>()).Returns(5);
        var url = Substitute.For<IPublicUrlProvider>();
        url.ApiBaseUrl.Returns("https://api.foodera.az");
        var handler = new SubmitStockRequestCommandHandler(
            repo, warehouses, Substitute.For<IUnitOfWork>(), Substitute.For<IAuditLogService>(), email,
            Substitute.For<INotificationService>(), accessor, tokens,
            NullLogger<SubmitStockRequestCommandHandler>.Instance, StockRequestFixtures.User(), url);

        await handler.Handle(new SubmitStockRequestCommand(9), default);

        await email.Received(1).SendAsync("boss@x.az", Arg.Any<string>(),
            Arg.Is<string>(b => b.Contains("https://api.foodera.az/api/StockRequests/9/approve-from-mail?token=tok")
                                && b.Contains("https://api.foodera.az/api/StockRequests/9/reject-from-mail?token=tok")
                                && !b.Contains("localhost")),
            Arg.Any<CancellationToken>());
    }
}
