using Application.Common.Responce;
using Application.CompanyDataReset.Commands.ResetCompanyData;
using Application.CompanyDataReset.Dtos.Request;
using Application.CompanyDataReset.Dtos.Response;
using Application.CompanyDataReset.Queries.GetCompanyDataSummary;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>Resetting a company's data. Irreversible.</summary>
[ApiController]
[Authorize(Policy = AppPermissions.CompanyDataReset)]
[Route("api/company-data")]
public class CompanyDataController : ControllerBase
{
    private readonly IMediator _mediator;

    public CompanyDataController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("{companyId:int}")]
    public async Task<IActionResult> Summary(int companyId, CancellationToken ct) =>
        Ok(BaseResponse<CompanyDataSummaryResponse>.Ok(await _mediator.Send(new GetCompanyDataSummaryQuery(companyId), ct)));

    [HttpPost("reset")]
    public async Task<IActionResult> Reset([FromBody] ResetCompanyDataRequest request, CancellationToken ct) =>
        Ok(BaseResponse<List<CompanyDataCountResponse>>.Ok(
            await _mediator.Send(new ResetCompanyDataCommand(request), ct), "Data sıfırlandı."));
}
