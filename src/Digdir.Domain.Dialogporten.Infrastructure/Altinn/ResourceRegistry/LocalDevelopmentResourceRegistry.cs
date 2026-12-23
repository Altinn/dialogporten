using System.Diagnostics.CodeAnalysis;
using Digdir.Domain.Dialogporten.Application.Common.Extensions.Enumerables;
using Digdir.Domain.Dialogporten.Application.Externals;
using Microsoft.EntityFrameworkCore;

namespace Digdir.Domain.Dialogporten.Infrastructure.Altinn.ResourceRegistry;

/// <summary>
/// Local development implementation of resource registry lookups with in-memory fallback data.
/// </summary>
internal class LocalDevelopmentResourceRegistry : IResourceRegistry
{
    private const string LocalResourceType = "LocalResourceType";
    private const string LocalOrgId = "742859274";
    private const string LocalOrgShortName = "ttd";
    private const string LocalStatus = "Active";
    private static readonly HashSet<ServiceResourceInformation> CachedResourceIds = new(new ServiceResourceInformationEqualityComparer());
    private readonly IDialogDbContext _db;
    private readonly IPartyResourceReferenceRepository _partyResourceReferenceRepository;

    public LocalDevelopmentResourceRegistry(IDialogDbContext db, IPartyResourceReferenceRepository partyResourceReferenceRepository)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
        _partyResourceReferenceRepository = partyResourceReferenceRepository;
    }

    /// <summary>
    /// Returns local resource metadata for an organization by scanning known dialogs.
    /// </summary>
    public async Task<IReadOnlyCollection<ServiceResourceInformation>> GetResourceInformationForOrg(string orgNumber, CancellationToken cancellationToken)
    {
        var newIds = await _db.Dialogs
            .Select(x => x.ServiceResource)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var id in newIds)
        {
            CachedResourceIds.Add(new ServiceResourceInformation(
                id,
                LocalResourceType,
                orgNumber,
                LocalOrgShortName,
                [new ResourceLocalization("nb", id)],
                [],
                false,
                LocalStatus));
        }

        return CachedResourceIds
            .Where(x => string.Equals(x.OwnerOrgNumber, orgNumber, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Returns local fallback metadata for a single service resource id.
    /// </summary>
    public virtual Task<ServiceResourceInformation?> GetResourceInformation(string serviceResourceId, CancellationToken cancellationToken)
    {
        var cachedResource = CachedResourceIds.FirstOrDefault(x =>
            string.Equals(x.ResourceId, serviceResourceId, StringComparison.OrdinalIgnoreCase));
        if (cachedResource is not null)
        {
            return Task.FromResult<ServiceResourceInformation?>(cachedResource);
        }

        var fallbackOwner = CachedResourceIds.FirstOrDefault();
        var ownerOrgNumber = fallbackOwner?.OwnerOrgNumber ?? LocalOrgId;
        var ownerOrgShortName = fallbackOwner?.OwnOrgShortName ?? LocalOrgShortName;

        return Task.FromResult<ServiceResourceInformation?>(
            new ServiceResourceInformation(
                serviceResourceId,
                LocalResourceType,
                ownerOrgNumber,
                ownerOrgShortName,
                [new ResourceLocalization("nb", serviceResourceId)],
                [],
                false,
                LocalStatus));
    }

    /// <summary>
    /// Returns local fallback metadata for all service resources referenced by known dialogs.
    /// </summary>
    public virtual async Task<IReadOnlyDictionary<string, ServiceResourceInformation>> GetResourceInformation(
        CancellationToken cancellationToken)
    {
        var serviceResources = await _partyResourceReferenceRepository.GetReferencedResources(cancellationToken);
        var resources = await Task.WhenAll(serviceResources.Select(x => GetResourceInformation(x, cancellationToken)));

        return resources
            .OfType<ServiceResourceInformation>()
            .DistinctBy(x => x.ResourceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.ResourceId, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns an empty subject-resource change stream in local development.
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static")]
    public IAsyncEnumerable<List<UpdatedSubjectResource>> GetUpdatedSubjectResources(DateTimeOffset _, int __, CancellationToken ___)
        => AsyncEnumerableExtensions.Empty<List<UpdatedSubjectResource>>();

    /// <summary>
    /// Returns no updated policy information in local development.
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static")]
    public Task<IReadOnlyCollection<UpdatedResourcePolicyInformation>> GetUpdatedResourcePolicyInformation(DateTimeOffset _, int __, CancellationToken ___)
        => Task.FromResult<IReadOnlyCollection<UpdatedResourcePolicyInformation>>(Array.Empty<UpdatedResourcePolicyInformation>());

    private sealed class ServiceResourceInformationEqualityComparer : IEqualityComparer<ServiceResourceInformation>
    {
        public bool Equals(ServiceResourceInformation? x, ServiceResourceInformation? y)
            => x?.ResourceId == y?.ResourceId && x?.OwnerOrgNumber == y?.OwnerOrgNumber;

        public int GetHashCode(ServiceResourceInformation obj)
            => HashCode.Combine(obj.ResourceId, obj.OwnerOrgNumber);
    }
}
