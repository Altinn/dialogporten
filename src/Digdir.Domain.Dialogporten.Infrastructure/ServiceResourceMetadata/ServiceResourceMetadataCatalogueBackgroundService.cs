using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Digdir.Domain.Dialogporten.Infrastructure.ServiceResourceMetadata;

internal sealed class ServiceResourceMetadataCatalogueBackgroundService : BackgroundService
{
    private static readonly TimeSpan InitInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(14);
    private readonly PeriodicTimer _timer = new(InitInterval);
    private readonly IServiceResourceMetadataCatalogue _serviceResourceMetadataCatalogue;
    private readonly ILogger<ServiceResourceMetadataCatalogueBackgroundService> _logger;

    public ServiceResourceMetadataCatalogueBackgroundService(
        IServiceResourceMetadataCatalogue serviceResourceMetadataCatalogue,
        ILogger<ServiceResourceMetadataCatalogueBackgroundService> logger)
    {
        ArgumentNullException.ThrowIfNull(serviceResourceMetadataCatalogue);
        ArgumentNullException.ThrowIfNull(logger);

        _serviceResourceMetadataCatalogue = serviceResourceMetadataCatalogue;
        _logger = logger;
    }

    public override void Dispose()
    {
        _timer.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await _timer.WaitForNextTickAsync(stoppingToken))
        {
            await RefreshAsync(stoppingToken);
            _timer.Period = RefreshInterval;
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _serviceResourceMetadataCatalogue.UpdateCache(cancellationToken);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(e, "An error occurred while building ServiceResourceMetadataCatalogue.");
        }
    }
}
