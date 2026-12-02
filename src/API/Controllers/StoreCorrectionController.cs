using Application.StoreMode.Corrections.Commands.CorrectStoreSale;
using Application.StoreMode.Corrections.Commands.ReopenStorePurchase;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>Corrections of posted store receipts and purchases; open only for companies the SuperAdmin allowed.</summary>
[ApiController]
[Authorize(Policy = AppPermissions.StoreCorrectionEdit)]
[Route("api/store/corrections")]
public class StoreCorrectionController : ControllerBase
{
    private readonly IMediator _mediator;

    public StoreCorrectionController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Changes the quantities, prices and payments of a posted sale of a still-open shift.</summary>
    [HttpPost("sales/{id:int}")]
    public async Task<ActionResult<StoreSaleResponse>> CorrectSale(int id, [FromBody] CorrectStoreSaleRequest request, CancellationToken ct)
        => Ok(await _mediator.Send(new CorrectStoreSaleCommand(id, request), ct));

    /// <summary>Takes a confirmed purchase back to a draft so it can be edited and confirmed again.</summary>
    [HttpPost("purchases/{id:int}/reopen")]
    public async Task<ActionResult<StorePurchaseResponse>> ReopenPurchase(int id, [FromBody] ReopenStorePurchaseRequest request, CancellationToken ct)
        => Ok(await _mediator.Send(new ReopenStorePurchaseCommand(id, request), ct));
}
