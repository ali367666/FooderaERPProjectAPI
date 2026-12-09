using Application.Counterparty.Dtos.Response;
using Application.Counterparty.Queries.GetCounterpartyCards;
using Application.Counterparty.Commands;
using Application.Counterparty.Commands.PayCounterpartyDebt;
using Application.Counterparty.Dtos.Request;
using Application.Counterparty.Dtos;
using Application.Counterparty.Queries;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class CounterpartiesController : ControllerBase
{
    private readonly IMediator _mediator;

    public CounterpartiesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.CounterpartyView)]
    [HttpGet]
    public async Task<ActionResult<List<CounterpartyResponse>>> GetAll([FromQuery] string? status)
    {
        // status: "active" (default — passive counterparties stay out of every picker), "passive" or "all".
        var result = await _mediator.Send(new GetAllCounterpartiesQuery(status));
        return Ok(result);
    }

    /// <summary>The fixed payment banks (Kapital, Paşa, ABB, QR kod) the POS offers on a card payment.</summary>
    [Authorize(Policy = AppPermissions.OrdersPay)]
    [HttpGet("banks")]
    public async Task<ActionResult<List<PaymentBankResponse>>> GetPaymentBanks()
    {
        var result = await _mediator.Send(new GetPaymentBanksQuery());
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.CounterpartyCreate)]
    [HttpPost]
    public async Task<ActionResult<CounterpartyResponse>> Create([FromBody] CreateCounterpartyRequest request)
    {
        var result = await _mediator.Send(new CreateCounterpartyCommand(request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.CounterpartyUpdate)]
    [HttpPut]
    public async Task<ActionResult<CounterpartyResponse>> Update([FromBody] UpdateCounterpartyRequest request)
    {
        var result = await _mediator.Send(new UpdateCounterpartyCommand(request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.CounterpartyDelete)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _mediator.Send(new DeleteCounterpartyCommand(id));
        return Ok();
    }

    /// <summary>Adds debt on top of the current one; the date and time are kept in the debt history.</summary>
    [Authorize(Policy = AppPermissions.CounterpartyUpdate)]
    [HttpPost("{id:int}/add-debt")]
    public async Task<ActionResult<CounterpartyResponse>> AddDebt(int id, [FromBody] AddCounterpartyDebtRequest request)
    {
        var result = await _mediator.Send(new AddCounterpartyDebtCommand(id, request));
        return Ok(result);
    }

    /// <summary>Every change of the counterparty's debt with its date and time, newest first.</summary>
    [Authorize(Policy = AppPermissions.CounterpartyView)]
    [HttpGet("{id:int}/debt-history")]
    public async Task<ActionResult<List<CounterpartyDebtEntryResponse>>> GetDebtHistory(int id)
    {
        var result = await _mediator.Send(new GetCounterpartyDebtHistoryQuery(id));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.CounterpartyUpdate)]
    [HttpPost("{id:int}/adjust-debt")]
    public async Task<ActionResult<CounterpartyResponse>> AdjustDebt(int id, [FromBody] AdjustCounterpartyDebtRequest request)
    {
        var result = await _mediator.Send(new AdjustCounterpartyDebtCommand(id, request));
        return Ok(result);
    }

    /// <summary>A debt paid at the cash desk: lowers the debt and puts the money into the branch's till in one step.</summary>
    [Authorize(Policy = AppPermissions.CounterpartyUpdate)]
    [Authorize(Policy = AppPermissions.CashRegisterManage)]
    [HttpPost("{id:int}/pay-debt")]
    public async Task<ActionResult<CounterpartyResponse>> PayDebt(
        int id, [FromBody] PayCounterpartyDebtRequest request, CancellationToken ct)
        => Ok(await _mediator.Send(new PayCounterpartyDebtCommand(id, request), ct));

    [Authorize(Policy = AppPermissions.CounterpartyView)]
    [HttpGet("summary")]
    public async Task<ActionResult<CounterpartyCards>> Summary(CancellationToken ct)
        => Ok(await _mediator.Send(new GetCounterpartyCardsQuery(), ct));
}
