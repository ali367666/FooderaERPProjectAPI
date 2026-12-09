using Microsoft.AspNetCore.RateLimiting;
using API.Extensions;
using Application.Auth.Commands.Login;
using Application.Auth.Commands.PosLogin;
using Application.Auth.Commands.RefreshToken;
using Application.Auth.Dtos;
using Application.Auth.Dtos.Requests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [EnableRateLimiting(RateLimitingExtensions.Login)]
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var command = new LoginCommand
        {
            Request = request,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [EnableRateLimiting(RateLimitingExtensions.Login)]
    [HttpPost("pos-login")]
    [AllowAnonymous]
    public async Task<IActionResult> PosLogin([FromBody] PosLoginRequest request)
    {
        var command = new PosLoginCommand
        {
            Request = request,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [EnableRateLimiting(RateLimitingExtensions.Refresh)]
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var command = new RefreshTokenCommand
        {
            Request = request,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }
}