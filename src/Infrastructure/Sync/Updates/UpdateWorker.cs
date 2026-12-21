using Application.Common.Interfaces;
using Application.Sync.Commands.FetchUpdate;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Sync.Updates;

/// <summary>
/// On a restaurant's server: looks for a newer release. Apart from <see cref="SyncWorker"/>, so that a long download
/// on a slow line does not hold back the sales. It also looks when the cloud refuses our old version's data: a newer
/// release is what cures that.
/// </summary>
public class UpdateWorker : BackgroundService
{
    private readonly IServiceProvider _provider;
    private readonly IDeploymentInfo _deployment;
    private readonly UpdateOptions _options;
    private readonly ILogger<UpdateWorker> _logger;

    public UpdateWorker(
        IServiceProvider provider,
        IDeploymentInfo deployment,
        IOptions<UpdateOptions> options,
        ILogger<UpdateWorker> logger)
    {
        _provider = provider;
        _deployment = deployment;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_deployment.IsLocal)
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.CheckMinutes)));
        do
        {
            try
            {
                using var scope = _provider.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new FetchUpdateCommand(), stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning("Looking for an update failed: {Reason}", ex.Message);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
