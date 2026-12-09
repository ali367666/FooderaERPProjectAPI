using API.Extensions;
using Microsoft.AspNetCore.RateLimiting;
using Application.PublicMenu.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers;

[Route("api/public-menu")]
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingExtensions.Public)]
public class PublicMenuController : ControllerBase
{
    private readonly IMediator _mediator;

    public PublicMenuController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("{restaurantId}")]
    public async Task<IActionResult> Get(int restaurantId, [FromQuery(Name = "t")] string? table, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPublicMenuQuery(restaurantId, table), cancellationToken);
        if (result is null)
            return NotFound();

        return Ok(result);
    }
}
