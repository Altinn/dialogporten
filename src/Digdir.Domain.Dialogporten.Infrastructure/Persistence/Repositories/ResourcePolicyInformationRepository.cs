using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Domain.ResourcePolicyInformation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ZiggyCreatures.Caching.Fusion;

namespace Digdir.Domain.Dialogporten.Infrastructure.Persistence.Repositories;

internal sealed class ResourcePolicyInformationRepository : IResourcePolicyInformationRepository
{
    internal const string MinimumAuthenticationLevelsCacheName = "ResourcePolicyInformationMinimumAuthenticationLevels";

    private const string MinimumAuthenticationLevelsCacheKey = MinimumAuthenticationLevelsCacheName;

    private readonly DialogDbContext _dbContext;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IFusionCache _minimumAuthenticationLevelsCache;

    public ResourcePolicyInformationRepository(
        DialogDbContext dbContext,
        IServiceScopeFactory scopeFactory,
        IFusionCacheProvider cacheProvider)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(cacheProvider);

        var minimumAuthenticationLevelsCache = cacheProvider.GetCache(MinimumAuthenticationLevelsCacheName);
        ArgumentNullException.ThrowIfNull(minimumAuthenticationLevelsCache);

        _dbContext = dbContext;
        _scopeFactory = scopeFactory;
        _minimumAuthenticationLevelsCache = minimumAuthenticationLevelsCache;
    }

    public async Task<IReadOnlyDictionary<string, MinimumAuthenticationLevels>> GetMinimumAuthenticationLevels(CancellationToken cancellationToken) =>
        await _minimumAuthenticationLevelsCache.GetOrSetAsync<Dictionary<string, MinimumAuthenticationLevels>>(
            MinimumAuthenticationLevelsCacheKey,
            FetchMinimumAuthenticationLevels,
            token: cancellationToken);

    private async Task<Dictionary<string, MinimumAuthenticationLevels>> FetchMinimumAuthenticationLevels(CancellationToken cancellationToken)
    {
        // Use a dedicated scope rather than the injected (request-scoped) DbContext. The factory can run detached
        // from the caller (soft-timeout background completion / eager refresh), after the request scope has been
        // disposed or while the caller is using its DbContext concurrently.
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DialogDbContext>();

        return await dbContext.ResourcePolicyInformation
            .AsNoTracking()
            .Select(x => new { x.Resource, x.MinimumAuthenticationLevel, x.MinimumSystemUserAuthenticationLevel })
            .ToDictionaryAsync(
                x => x.Resource,
                x => new MinimumAuthenticationLevels(x.MinimumAuthenticationLevel, x.MinimumSystemUserAuthenticationLevel),
                StringComparer.OrdinalIgnoreCase,
                cancellationToken);
    }

    public async Task<DateTimeOffset> GetLastUpdatedAt(
        TimeSpan? timeSkew = null,
        CancellationToken cancellationToken = default)
    {
        var lastUpdatedAt = await _dbContext.ResourcePolicyInformation
            .Select(x => x.UpdatedAt)
            .DefaultIfEmpty()
            .MaxAsync(cancellationToken);

        return timeSkew.HasValue
            ? lastUpdatedAt.Add(timeSkew.Value)
            : lastUpdatedAt;
    }

    public async Task<int> Merge(IReadOnlyCollection<ResourcePolicyInformation> resourceMetadata, CancellationToken cancellationToken)
    {
        // language=sql
        const string sql =
            $"""
            with source as (
            	SELECT *
            	FROM unnest(@ids, @resources, @minimumAuthenticationLevels, @minimumSystemUserAuthenticationLevels, @createdAts, @updatedAts) 
            	    as s(id, resource, minimumSecurityLevel, minimumSystemUserSecurityLevel, createdAt, updatedAt)
            )
            merge into "{nameof(ResourcePolicyInformation)}" t
            using source s
            on t."{nameof(ResourcePolicyInformation.Resource)}" = s.resource
            when matched then
              	update set 
              	    "{nameof(ResourcePolicyInformation.UpdatedAt)}" = s.updatedAt,
                    "{nameof(ResourcePolicyInformation.MinimumAuthenticationLevel)}" = s.minimumSecurityLevel,
              	    "{nameof(ResourcePolicyInformation.MinimumSystemUserAuthenticationLevel)}" = s.minimumSystemUserSecurityLevel
            when not matched then
              	insert ("{nameof(ResourcePolicyInformation.Id)}", "{nameof(ResourcePolicyInformation.Resource)}", "{nameof(ResourcePolicyInformation.MinimumAuthenticationLevel)}", "{nameof(ResourcePolicyInformation.MinimumSystemUserAuthenticationLevel)}", "{nameof(ResourcePolicyInformation.CreatedAt)}", "{nameof(ResourcePolicyInformation.UpdatedAt)}")
              	values (s.id, s.resource, s.minimumSecurityLevel, s.minimumSystemUserSecurityLevel, s.createdAt, s.updatedAt);
            """;

        if (resourceMetadata.Count == 0)
        {
            return 0;
        }

        var mergeCount = await _dbContext.Database.ExecuteSqlRawAsync(sql,
            [
                new NpgsqlParameter("ids", resourceMetadata.Select(x => x.Id).ToArray()),
                new NpgsqlParameter("resources", resourceMetadata.Select(x => x.Resource).ToArray()),
                new NpgsqlParameter("minimumAuthenticationLevels", resourceMetadata.Select(x => x.MinimumAuthenticationLevel).ToArray()),
                new NpgsqlParameter("minimumSystemUserAuthenticationLevels", resourceMetadata.Select(x => x.MinimumSystemUserAuthenticationLevel).ToArray()),
                new NpgsqlParameter("createdAts", resourceMetadata.Select(x => x.CreatedAt).ToArray()),
                new NpgsqlParameter("updatedAts", resourceMetadata.Select(x => x.UpdatedAt).ToArray())
            ], cancellationToken);

        await _minimumAuthenticationLevelsCache.ExpireAsync(
            MinimumAuthenticationLevelsCacheKey,
            token: cancellationToken);

        return mergeCount;
    }
}
