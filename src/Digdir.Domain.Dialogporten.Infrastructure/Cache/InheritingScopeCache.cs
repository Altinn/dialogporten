using Digdir.Domain.Dialogporten.Application.Common.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ZiggyCreatures.Caching.Fusion;

namespace Digdir.Domain.Dialogporten.Infrastructure.Cache;

internal interface ICacheFactory;

internal class InheritingScopeCache<TFactory>(
    string cacheName,
    IServiceProvider serviceProvider,
    IFusionCacheProvider cacheProvider,
    IHostApplicationLifetime applicationLifetime) where TFactory : ICacheFactory
{
    private readonly IFusionCache _cache = cacheProvider.GetCache(cacheName);

    protected async Task<TResult> GetOrSetAsyncScoped<TResult>(
        string key,
        Func<TFactory, CancellationToken, Task<TResult>> factoryInvoke,
        CancellationToken ct
    )
    {
        var scopeSnapshot = serviceProvider.GetInheritableScopeStateSnapshot();

        return await _cache
            .GetOrSetAsync(key, async factoryCt =>
            {
                await using var scope = serviceProvider.CreateInheritingAsyncScope(scopeSnapshot);
                var factory = scope.ServiceProvider.GetRequiredService<TFactory>();

                return await factoryInvoke(factory, factoryCt);
            }, token: applicationLifetime.ApplicationStopping)
            .AsTask()
            .WaitAsync(ct);
    }
}
