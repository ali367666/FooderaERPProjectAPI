using Microsoft.AspNetCore.RateLimiting;
using API.Extensions;
using System.Net;
using Application.StockRequests.Dtos.Response;
using Application.StockRequests.Queries.GetStockRequestCards;
using Application.Common.Responce;
using Application.StockRequests.Commands.Approve;
using Application.StockRequests.Commands.Create;
using Application.StockRequests.Commands.Delete;
using Application.StockRequests.Commands.Recall;
using Application.StockRequests.Commands.Reject;
using Application.StockRequests.Commands.Submit;
using Application.StockRequests.Commands.Update;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.StockRequests.Dtos.Request;
using Application.StockRequests.Queries.GetAll;
using Application.StockRequests.Queries.GetById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StockRequestsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IMailActionTokenService _mailActionTokenService;

    public StockRequestsController(IMediator mediator, IMailActionTokenService mailActionTokenService)
    {
        _mediator = mediator;
        _mailActionTokenService = mailActionTokenService;
    }

    private static IActionResult InvalidMailLinkResult() => new ContentResult
    {
        Content = @"
<html>
    <body style='font-family:Arial,sans-serif;padding:30px;'>
        <h2>Link is invalid or has expired</h2>
        <p>Please ask for a new approval email.</p>
    </body>
</html>",
        ContentType = "text/html",
        StatusCode = 400
    };

    [Authorize(Policy = AppPermissions.StockRequestCreate)]
    [HttpPost]
    public async Task<ActionResult<BaseResponse<int>>> Create([FromBody] CreateStockRequestRequest request)
    {
        var result = await _mediator.Send(new CreateStockRequestCommand(request));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestUpdate)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<BaseResponse>> Update(int id, [FromBody] UpdateStockRequestRequest request)
    {
        var result = await _mediator.Send(new UpdateStockRequestCommand(id, request));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestSubmit)]
    [HttpPost("{id:int}/submit")]
    public async Task<ActionResult<BaseResponse>> Submit(int id)
    {
        var result = await _mediator.Send(new SubmitStockRequestCommand(id));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestRecall)]
    [HttpPost("{id:int}/recall")]
    public async Task<ActionResult<BaseResponse>> Recall(int id)
    {
        var result = await _mediator.Send(new RecallStockRequestCommand(id));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestApprove)]
    [HttpPost("{id:int}/approve")]
    public async Task<ActionResult<BaseResponse>> Approve(int id)
    {
        var result = await _mediator.Send(new ApproveStockRequestCommand(id));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestReject)]
    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<BaseResponse>> Reject(int id)
    {
        var result = await _mediator.Send(new RejectStockRequestCommand(id));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestView)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetStockRequestByIdQuery(id));

        if (!result.Success)
            return NotFound(result);

        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestView)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? companyId)
    {
        var result = await _mediator.Send(new GetAllStockRequestsQuery(companyId));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.StockRequestDelete)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _mediator.Send(new DeleteStockRequestCommand(id));

        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpGet("{id:int}/approve-from-mail")]
    public IActionResult ApproveFromMail(int id, [FromQuery] string? token)
        => _mailActionTokenService.IsValid(id, token)
            ? MailConfirmPage(id, token!, "approve-from-mail", "təsdiq edilsin", "Təsdiqlə")
            : InvalidMailLinkResult();

    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("{id:int}/approve-from-mail")]
    public async Task<IActionResult> ConfirmApproveFromMail(int id, [FromQuery] string? token)
    {
        if (!_mailActionTokenService.IsValid(id, token))
            return InvalidMailLinkResult();

        var result = await _mediator.Send(new ApproveStockRequestCommand(id, ByMailLink: true));
        return result.Success
            ? MailPage($"Anbar sorğusu #{id} təsdiq edildi.")
            : MailPage($"Təsdiq alınmadı: {WebUtility.HtmlEncode(result.Message)}");
    }

    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpGet("{id:int}/reject-from-mail")]
    public IActionResult RejectFromMail(int id, [FromQuery] string? token)
        => _mailActionTokenService.IsValid(id, token)
            ? MailConfirmPage(id, token!, "reject-from-mail", "rədd edilsin", "Rədd et")
            : InvalidMailLinkResult();

    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("{id:int}/reject-from-mail")]
    public async Task<IActionResult> ConfirmRejectFromMail(int id, [FromQuery] string? token)
    {
        if (!_mailActionTokenService.IsValid(id, token))
            return InvalidMailLinkResult();

        var result = await _mediator.Send(new RejectStockRequestCommand(id, ByMailLink: true));
        return result.Success
            ? MailPage($"Anbar sorğusu #{id} rədd edildi.")
            : MailPage($"Rədd etmək alınmadı: {WebUtility.HtmlEncode(result.Message)}");
    }

    /// <summary>
    /// Opening the link only asks: mail programs open links by themselves to scan them, and that must not
    /// approve or reject anything. The form posts back to the same address.
    /// </summary>
    private static IActionResult MailConfirmPage(int id, string token, string action, string question, string button)
        => MailPage(
            $"Anbar sorğusu #{id} {question}?",
            $"<form method='post' action='{action}?token={Uri.EscapeDataString(token)}'>" +
            $"<button type='submit' style='font-size:16px;padding:10px 24px;'>{button}</button></form>");

    private static ContentResult MailPage(string heading, string extra = "") => new()
    {
        Content = "<html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'></head>" +
                  $"<body style='font-family:Arial,sans-serif;padding:30px;'><h2>{heading}</h2>{extra}</body></html>",
        ContentType = "text/html; charset=utf-8",
    };

    [Authorize(Policy = AppPermissions.StockRequestView)]
    [HttpGet("summary")]
    public async Task<ActionResult<StockRequestCards>> Summary(CancellationToken ct)
        => Ok(await _mediator.Send(new GetStockRequestCardsQuery(), ct));
}