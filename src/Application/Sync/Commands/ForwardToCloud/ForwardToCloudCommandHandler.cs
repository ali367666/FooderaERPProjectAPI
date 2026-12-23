using System.Text;
using System.Text.RegularExpressions;
using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Commands.DownloadCloudData;
using Application.Sync.Commands.UploadChanges;
using Application.Sync.Dtos.Response;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Application.Sync.Commands.ForwardToCloud;

public class ForwardToCloudCommandHandler : IRequestHandler<ForwardToCloudCommand, ForwardedResponse>
{
    private readonly ILocalSyncRepository _local;
    private readonly ICloudSyncClient _cloud;
    private readonly ISyncSnapshotRepository _snapshots;
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ForwardToCloudCommandHandler> _logger;

    public ForwardToCloudCommandHandler(
        ILocalSyncRepository local,
        ICloudSyncClient cloud,
        ISyncSnapshotRepository snapshots,
        IMediator mediator,
        IConfiguration configuration,
        ILogger<ForwardToCloudCommandHandler> logger)
    {
        _local = local;
        _cloud = cloud;
        _snapshots = snapshots;
        _mediator = mediator;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<ForwardedResponse> Handle(ForwardToCloudCommand command, CancellationToken cancellationToken)
    {
        var state = await _local.GetStateAsync(cancellationToken)
            ?? throw new BadRequestException("Server buluda qoşulmayıb.");
        // User numbers of another company (the installation's own administrator) mean someone else in the cloud.
        if (command.CompanyId != state.CloudCompanyId)
            throw new BadRequestException("Bu dəyişikliyi şirkətin öz hesabı ilə daxil olub edin.");

        var request = command.Request;
        request.SchemaVersion = _snapshots.SchemaVersion;
        request.Body = WithCloudFileAddresses(request.ContentType, request.Body, state.CloudUrl);

        // So the cloud decides knowing what has been sold here (a table with an open order is not removed).
        await TryAsync(new UploadChangesCommand(), cancellationToken);

        var response = await _cloud.ForwardAsync(state.CloudUrl, _local.ReadToken(state), request, cancellationToken);

        if (response.IsSuccess)
            await TryAsync(new DownloadCloudDataCommand(), cancellationToken);

        return response;
    }

    /// <summary>
    /// A picture is shown here under this server's own address; the cloud (and its other restaurants) must be
    /// given the cloud's.
    /// </summary>
    private byte[] WithCloudFileAddresses(string? contentType, byte[] body, string cloudUrl)
    {
        var bucket = _configuration["Minio:Bucket"];
        if (body.Length == 0 || string.IsNullOrWhiteSpace(bucket)
            || contentType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
            return body;

        var text = Encoding.UTF8.GetString(body);
        var replaced = Regex.Replace(
            text, $"https?://[^/\"\\\\ ]+/{Regex.Escape(bucket)}/", $"{cloudUrl.TrimEnd('/')}/{bucket}/");
        return replaced == text ? body : Encoding.UTF8.GetBytes(replaced);
    }

    private async Task TryAsync(IRequest step, CancellationToken cancellationToken)
    {
        try
        {
            await _mediator.Send(step, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The background round does it again within a minute.
            _logger.LogWarning("Sync step {Step} failed: {Reason}", step.GetType().Name, ex.Message);
        }
    }
}
