using Application.Common.Interfaces;
using Application.Sync.Commands.DownloadCloudData;
using Application.Sync.Commands.RefillIdRanges;
using Application.Sync.Commands.UploadChanges;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Sync;

/// <summary>On a restaurant's own server: every minute keeps the ids supplied and the cloud's data up to date.</summary>
public class SyncWorker : BackgroundService
{
    private readonly IServiceProvider _provider;
    private readonly IDeploymentInfo _deployment;
    private readonly ILogger<SyncWorker> _logger;

    public SyncWorker(IServiceProvider provider, IDeploymentInfo deployment, ILogger<SyncWorker> logger)
    {
        _provider = provider;
        _deployment = deployment;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_deployment.IsLocal)
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            await RunAsync(new RefillIdRangesCommand(), stoppingToken);
            // Sending first, so that what is downloaded already knows about it.
            await RunAsync(new UploadChangesCommand(), stoppingToken);
            await RunAsync(new DownloadCloudDataCommand(), stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunAsync(IRequest command, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _provider.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(command, stoppingToken);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // No internet is normal here: the next round tries again.
            _logger.LogWarning("Sync step {Step} failed: {Reason}", command.GetType().Name, ex.Message);
        }
    }
}
