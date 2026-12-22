using Application.Common.Exceptions;
using API.Helpers;
using Application.Sync.Commands.ReportSecurityAlert;
using Application.Sync.Commands.RequestUpdateInstall;
using Application.Sync.Queries.GetUpdateStatus;
using API.Extensions;
using Application.Sync.Commands.ConnectToCloud;
using Application.Sync.Commands.CreatePairingCode;
using Application.Sync.Commands.DownloadCloudData;
using Application.Sync.Commands.IssueIdBlocks;
using Application.Sync.Commands.PairServer;
using Application.Sync.Commands.ReceiveChanges;
using Application.Sync.Commands.RevokeBranchServer;
using Application.Sync.Commands.UploadChanges;
using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using Application.Sync.Queries.GetBranchServers;
using Application.Sync.Queries.GetSnapshot;
using Application.Sync.Queries.GetSyncStatus;
using Domain.Constants;
using Application.Sync.Queries.GetBranchLicense;
using Application.Sync.Queries.GetRelease;
using Application.Sync.Queries.GetReleasePackage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class SyncController : ControllerBase
{
    private readonly IMediator _mediator;

    public SyncController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // ---- cloud: platform SuperAdmin --------------------------------------------------------

    /// <summary>One-time code for pairing a branch's own server.</summary>
    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpPost("pairing-codes")]
    public async Task<ActionResult<PairingCodeResponse>> CreatePairingCode([FromBody] CreatePairingCodeRequest request) =>
        Ok(await _mediator.Send(new CreatePairingCodeCommand(request)));

    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpGet("servers/{companyId:int}")]
    public async Task<ActionResult<List<BranchServerResponse>>> GetServers(int companyId) =>
        Ok(await _mediator.Send(new GetBranchServersQuery(companyId)));

    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpDelete("servers/{id:int}")]
    public async Task<IActionResult> Revoke(int id)
    {
        await _mediator.Send(new RevokeBranchServerCommand(id));
        return NoContent();
    }

    // ---- cloud: called by a restaurant's server --------------------------------------------

    [EnableRateLimiting(RateLimitingExtensions.Secret)]
    [AllowAnonymous]
    [HttpPost("pair")]
    public async Task<ActionResult<PairServerResponse>> Pair([FromBody] PairServerRequest request) =>
        Ok(await _mediator.Send(new PairServerCommand(request)));

    /// <summary>Signed in with the server's own token, not with a user.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("id-blocks")]
    public async Task<ActionResult<List<IdBlockResponse>>> IdBlocks(
        [FromHeader(Name = "X-Branch-Token")] string token, [FromBody] IdBlocksRequest request) =>
        Ok(await _mediator.Send(new IssueIdBlocksCommand(token, request)));

    /// <summary>The company's menu, users, tables and settings — the tables that changed since last time.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("snapshot")]
    public async Task<ActionResult<SnapshotResponse>> Snapshot(
        [FromHeader(Name = "X-Branch-Token")] string token, [FromBody] SnapshotRequest request) =>
        Ok(await _mediator.Send(new GetSnapshotQuery(token, request)));

    /// <summary>A licence key for what the company has paid, so the restaurant need not type one in.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("license")]
    public async Task<ActionResult<BranchLicenseResponse>> License(
        [FromHeader(Name = "X-Branch-Token")] string token) =>
        Ok(await _mediator.Send(new GetBranchLicenseQuery(token)));

    /// <summary>Wrong keys, or a locked computer, at a restaurant.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Secret)]
    [AllowAnonymous]
    [HttpPost("security-alert")]
    public async Task<IActionResult> SecurityAlert(
        [FromHeader(Name = "X-Branch-Token")] string token, [FromBody] SecurityAlertRequest request)
    {
        await _mediator.Send(new ReportSecurityAlertCommand(token, request));
        return Ok(new { });
    }

    /// <summary>The release restaurant servers are to move to, as signed by the developer.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("release")]
    public async Task<ActionResult<ReleaseResponse>> Release([FromHeader(Name = "X-Branch-Token")] string token) =>
        Ok(await _mediator.Send(new GetReleaseQuery(token)));

    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("release/package")]
    public async Task<IActionResult> ReleasePackage([FromHeader(Name = "X-Branch-Token")] string token) =>
        File(await _mediator.Send(new GetReleasePackageQuery(token)), "application/zip", "package.zip");

    /// <summary>The restaurant's sales, shifts, stock and so on.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Public)]
    [AllowAnonymous]
    [HttpPost("upload")]
    public async Task<ActionResult<UploadResponse>> Upload(
        [FromHeader(Name = "X-Branch-Token")] string token, [FromBody] UploadRequest request) =>
        Ok(await _mediator.Send(new ReceiveChangesCommand(token, request)));

    // ---- restaurant's server ---------------------------------------------------------------

    /// <summary>"Send now", without waiting for the background round.</summary>
    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpPost("send")]
    public async Task<ActionResult<SyncStatusResponse>> Send()
    {
        await _mediator.Send(new UploadChangesCommand());
        return Ok(await _mediator.Send(new GetSyncStatusQuery()));
    }

    /// <summary>"Refresh now", without waiting for the background round.</summary>
    [Authorize(Policy = AppPermissions.CompanyUpdate)]
    [HttpPost("download")]
    public async Task<ActionResult<SyncStatusResponse>> Download()
    {
        await _mediator.Send(new DownloadCloudDataCommand());
        return Ok(await _mediator.Send(new GetSyncStatusQuery()));
    }

    /// <summary>The installer's step: join the cloud with a one-time code, with no account on this server.</summary>
    [EnableRateLimiting(RateLimitingExtensions.Secret)]
    [AllowAnonymous]
    [HttpPost("setup")]
    public async Task<ActionResult<SyncStatusResponse>> Setup([FromBody] ConnectToCloudRequest request)
    {
        if (!ServerComputer.Is(HttpContext.Connection.RemoteIpAddress))
            throw new BadRequestException("Qoşulma yalnız server kompüterindən edilir.");

        return Ok(await _mediator.Send(new ConnectToCloudCommand(request, DuringInstallation: true)));
    }

    [HttpPost("connect")]
    public async Task<ActionResult<SyncStatusResponse>> Connect([FromBody] ConnectToCloudRequest request) =>
        Ok(await _mediator.Send(new ConnectToCloudCommand(request)));

    [HttpGet("status")]
    public async Task<ActionResult<SyncStatusResponse>> Status() =>
        Ok(await _mediator.Send(new GetSyncStatusQuery()));

    // ---- restaurant: its own administrator updates it ---------------------------------------

    [Authorize(Policy = AppPermissions.CompanySettingsUpdate)]
    [HttpGet("update")]
    public async Task<ActionResult<UpdateStatusResponse>> Update() =>
        Ok(await _mediator.Send(new GetUpdateStatusQuery(ServerComputer.Is(HttpContext.Connection.RemoteIpAddress))));

    [Authorize(Policy = AppPermissions.CompanySettingsUpdate)]
    [HttpPost("update/install")]
    public async Task<IActionResult> InstallUpdate()
    {
        await _mediator.Send(new RequestUpdateInstallCommand(ServerComputer.Is(HttpContext.Connection.RemoteIpAddress)));
        return NoContent();
    }
}
