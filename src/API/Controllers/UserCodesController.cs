using Application.Common.Responce;
using Application.UserCodes.Dtos.Response;
using Application.UserCodes.Queries.GetUserCode;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Route("api/users")]
[ApiController]
[Authorize]
public class UserCodesController : ControllerBase
{
    private readonly IMediator _mediator;

    public UserCodesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Whoever may give an account a new code may read the one it has.</summary>
    [Authorize(Policy = AppPermissions.UserUpdate)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("{id:int}/code")]
    public async Task<IActionResult> Get([FromRoute] int id, CancellationToken cancellationToken)
    {
        var code = await _mediator.Send(new GetUserCodeQuery(id), cancellationToken);
        if (code is null)
            return NotFound(BaseResponse.Fail("İstifadəçi tapılmadı."));
        return Ok(BaseResponse<UserCodeResponse>.Ok(code));
    }
}
