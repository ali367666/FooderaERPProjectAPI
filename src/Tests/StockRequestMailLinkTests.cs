using API.Controllers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Responce;
using Application.StockRequests.Commands.Approve;
using Application.StockRequests.Commands.Reject;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Request = Domain.Entities.WarehouseAndStock.StockRequest;

namespace Tests;

public class StockRequestMailLinkTests
{
    private static IStockRequestRepository Repository(Request entity)
    {
        var repo = Substitute.For<IStockRequestRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    [Fact]
    public async Task The_signed_link_approves_for_a_visitor_who_is_not_signed_in()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var visitor = StockRequestFixtures.User(companyId: 0);
        var handler = new ApproveStockRequestCommandHandler(
            Repository(entity), Substitute.For<IWarehouseRepository>(), Substitute.For<IUnitOfWork>(),
            Substitute.For<IAuditLogService>(), Substitute.For<IEmailService>(),
            NullLogger<ApproveStockRequestCommandHandler>.Instance, visitor, StockRequestFixtures.Notifier(visitor));

        var result = await handler.Handle(new ApproveStockRequestCommand(9, ByMailLink: true), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Approved, entity.Status);
    }

    [Fact]
    public async Task The_signed_link_rejects_for_a_visitor_who_is_not_signed_in()
    {
        var entity = StockRequestFixtures.Req(StockRequestStatus.Submitted);
        var visitor = StockRequestFixtures.User(companyId: 0);
        var handler = new RejectStockRequestCommandHandler(
            Repository(entity), Substitute.For<IWarehouseRepository>(), Substitute.For<IUnitOfWork>(),
            Substitute.For<IAuditLogService>(), Substitute.For<IEmailService>(),
            NullLogger<RejectStockRequestCommandHandler>.Instance, visitor, StockRequestFixtures.Notifier(visitor));

        var result = await handler.Handle(new RejectStockRequestCommand(9, ByMailLink: true), default);

        Assert.True(result.Success);
        Assert.Equal(StockRequestStatus.Rejected, entity.Status);
    }

    private static (StockRequestsController Controller, IMediator Mediator) Controller(bool validToken)
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ApproveStockRequestCommand>(), Arg.Any<CancellationToken>()).Returns(BaseResponse.Ok("ok"));
        mediator.Send(Arg.Any<RejectStockRequestCommand>(), Arg.Any<CancellationToken>()).Returns(BaseResponse.Ok("ok"));
        var tokens = Substitute.For<IMailActionTokenService>();
        tokens.IsValid(9, "tok").Returns(validToken);
        return (new StockRequestsController(mediator, tokens), mediator);
    }

    [Fact]
    public void Opening_the_link_only_asks_so_a_mail_scanner_changes_nothing()
    {
        var (controller, mediator) = Controller(validToken: true);

        var approve = Assert.IsType<ContentResult>(controller.ApproveFromMail(9, "tok"));
        var reject = Assert.IsType<ContentResult>(controller.RejectFromMail(9, "tok"));

        Assert.Contains("method='post'", approve.Content);
        Assert.Contains("approve-from-mail?token=tok", approve.Content);
        Assert.Contains("reject-from-mail?token=tok", reject.Content);
        Assert.Empty(mediator.ReceivedCalls());
    }

    [Fact]
    public async Task Pressing_the_button_does_it()
    {
        var (controller, mediator) = Controller(validToken: true);

        await controller.ConfirmApproveFromMail(9, "tok");
        await controller.ConfirmRejectFromMail(9, "tok");

        await mediator.Received(1).Send(new ApproveStockRequestCommand(9, true), Arg.Any<CancellationToken>());
        await mediator.Received(1).Send(new RejectStockRequestCommand(9, true), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_wrong_or_expired_token_does_nothing()
    {
        var (controller, mediator) = Controller(validToken: false);

        controller.ApproveFromMail(9, "tok");
        await controller.ConfirmApproveFromMail(9, "tok");
        await controller.ConfirmRejectFromMail(9, "tok");

        Assert.Empty(mediator.ReceivedCalls());
    }
}
