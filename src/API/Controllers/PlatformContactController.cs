using Application.Common.Responce;
using Application.PlatformContacts.Commands.SavePlatformContact;
using Application.PlatformContacts.Dtos.Request;
using Application.PlatformContacts.Dtos.Response;
using Application.PlatformContacts.Queries.GetPlatformContact;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>Our contacts, shown to every signed-in user; only the SuperAdmin changes them.</summary>
[ApiController]
[Authorize]
[Route("api/platform-contact")]
public class PlatformContactController : ControllerBase
{
    private readonly IMediator _mediator;

    public PlatformContactController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(BaseResponse<PlatformContactResponse?>.Ok(await _mediator.Send(new GetPlatformContactQuery(), ct)));

    [Authorize(Roles = AppRoles.SuperAdmin)]
    [HttpPut]
    public async Task<IActionResult> Save([FromBody] SavePlatformContactRequest request, CancellationToken ct) =>
        Ok(BaseResponse<PlatformContactResponse>.Ok(await _mediator.Send(new SavePlatformContactCommand(request), ct), "Yadda saxlanıldı."));
}
