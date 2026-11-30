using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ZiggyCreatures.Caching.Fusion;

namespace Digdir.Domain.Dialogporten.Infrastructure.ServiceResourceMetadata;

internal sealed class ServiceResourceMetadataCatalogueHostedService : BackgroundService
{
    private readonly PeriodicTimer _timer;
    private readonly IServiceResourceMetadataCatalogue _serviceResourceMetadataCatalogue;
    private readonly ILogger<ServiceResourceMetadataCatalogueHostedService> _logger;

    public ServiceResourceMetadataCatalogueHostedService(
        IServiceResourceMetadataCatalogue serviceResourceMetadataCatalogue,
        IFusionCacheProvider cacheProvider,
        ILogger<ServiceResourceMetadataCatalogueHostedService> logger
    )
    {
        ArgumentNullException.ThrowIfNull(serviceResourceMetadataCatalogue);
        ArgumentNullException.ThrowIfNull(cacheProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _serviceResourceMetadataCatalogue = serviceResourceMetadataCatalogue;
        _logger = logger;
        _timer = new(GetRefreshInterval(cacheProvider));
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
            await TryRefreshAsync(stoppingToken);
        }
    }

    /// <summary>
    /// Calculates a refresh interval that is guaranteed to always keep the cache warm
    /// </summary>
    private static TimeSpan GetRefreshInterval(IFusionCacheProvider cacheProvider)
    {
        var options = cacheProvider
            .GetCache(ServiceResourceMetadataCatalogue.CacheName)
            .DefaultEntryOptions;

        var threshold = options.EagerRefreshThreshold;
        if (threshold is not (> 0f and < 1f))
        {
            throw new InvalidOperationException(
                $"The '{ServiceResourceMetadataCatalogue.CacheName}' cache must have an EagerRefreshThreshold " +
                $"between 0 and 1 (exclusive), but was '{threshold}'.");
        }

        var eagerRefreshWindow = options.Duration * (1 - threshold.Value);
        var safetyThreshold = 0.8f;
        return eagerRefreshWindow * safetyThreshold;
    }

    private async Task<bool> TryRefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _serviceResourceMetadataCatalogue.GetEntries(cancellationToken);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(e, "An error occurred while building ServiceResourceMetadataCatalogue.");
            return false;
        }

        return true;
    }
}
