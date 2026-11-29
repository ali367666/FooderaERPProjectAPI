using Application.Common.Responce;
using Application.CompanyEmail.Commands.DeleteCompanyEmailSettings;
using Application.CompanyEmail.Commands.SaveCompanyEmailSettings;
using Application.CompanyEmail.Commands.SendTestEmail;
using Application.CompanyEmail.Dtos.Request;
using Application.CompanyEmail.Dtos.Response;
using Application.CompanyEmail.Queries.GetCompanyEmailSettings;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Route("api/company-settings/email")]
[ApiController]
[Authorize]
public class CompanyEmailSettingsController : ControllerBase
{
    private readonly IMediator _mediator;

    public CompanyEmailSettingsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.CompanySettingsView)]
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
        => Ok(BaseResponse<CompanyEmailSettingsDto>.Ok(await _mediator.Send(new GetCompanyEmailSettingsQuery(), cancellationToken)));

    [Authorize(Policy = AppPermissions.CompanySettingsUpdate)]
    [HttpPut]
    public async Task<IActionResult> Save([FromBody] SaveCompanyEmailSettingsRequest request, CancellationToken cancellationToken)
        => Ok(BaseResponse<CompanyEmailSettingsDto>.Ok(
            await _mediator.Send(new SaveCompanyEmailSettingsCommand(request), cancellationToken), "Poçt ayarları yadda saxlanıldı."));

    [Authorize(Policy = AppPermissions.CompanySettingsUpdate)]
    [HttpDelete]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteCompanyEmailSettingsCommand(), cancellationToken);
        return Ok(BaseResponse.Ok("Poçt ayarları silindi."));
    }

    [Authorize(Policy = AppPermissions.CompanySettingsUpdate)]
    [HttpPost("test")]
    public async Task<IActionResult> SendTest([FromBody] SendTestEmailRequest request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new SendTestEmailCommand(request), cancellationToken);
        return Ok(BaseResponse.Ok("Test məktubu göndərildi."));
    }
}
