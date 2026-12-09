using Digdir.Domain.Dialogporten.Application.Common;
using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Constants = Digdir.Domain.Dialogporten.Domain.Common.Constants;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

public interface IServiceResourceMetadataItemBuilder
{
    /// <summary>
    /// Builds enriched service resource metadata items for the given (full URN) resources. The items are not
    /// ordered here; display ordering (and per-request language pruning) is applied by the query handlers via
    /// <c>ServiceResourceMetadataPruneExtensions.ToSortedPrunedItems</c>. Pass <paramref name="languages"/>
    /// = null to build the full, all-language items (the form cached by
    /// <see cref="IServiceResourceMetadataCatalogue"/>); pruning copies, so the shared cached items are never mutated.
    /// </summary>
    Task<List<ServiceResourceMetadataItemDto>> BuildItems(
        IReadOnlyCollection<string> serviceResources,
        IReadOnlyList<string>? languages,
        CancellationToken ct
    );
}

internal sealed class ServiceResourceMetadataItemBuilder : IServiceResourceMetadataItemBuilder
{
    private readonly ISubjectResourceRepository _subjectResourceRepository;
    private readonly IResourceRegistry _resourceRegistry;
    private readonly IServiceOwnerNameRegistry _serviceOwnerNameRegistry;
    private readonly IResourcePolicyInformationRepository _resourcePolicyInformationRepository;
    private readonly IAccessManagementMetadata _accessManagementMetadata;
    private readonly IMetadataLinkProvider _metadataLinkProvider;

    public ServiceResourceMetadataItemBuilder(
        ISubjectResourceRepository subjectResourceRepository,
        IResourceRegistry resourceRegistry,
        IServiceOwnerNameRegistry serviceOwnerNameRegistry,
        IResourcePolicyInformationRepository resourcePolicyInformationRepository,
        IAccessManagementMetadata accessManagementMetadata,
        IMetadataLinkProvider metadataLinkProvider)
    {
        ArgumentNullException.ThrowIfNull(subjectResourceRepository);
        ArgumentNullException.ThrowIfNull(resourceRegistry);
        ArgumentNullException.ThrowIfNull(serviceOwnerNameRegistry);
        ArgumentNullException.ThrowIfNull(resourcePolicyInformationRepository);
        ArgumentNullException.ThrowIfNull(accessManagementMetadata);
        ArgumentNullException.ThrowIfNull(metadataLinkProvider);

        _subjectResourceRepository = subjectResourceRepository;
        _resourceRegistry = resourceRegistry;
        _serviceOwnerNameRegistry = serviceOwnerNameRegistry;
        _resourcePolicyInformationRepository = resourcePolicyInformationRepository;
        _accessManagementMetadata = accessManagementMetadata;
        _metadataLinkProvider = metadataLinkProvider;
    }

    public async Task<List<ServiceResourceMetadataItemDto>> BuildItems(
        IReadOnlyCollection<string> serviceResources,
        IReadOnlyList<string>? languages,
        CancellationToken ct)
    {
        if (serviceResources.Count == 0)
        {
            return [];
        }

        var subjectsByResourceTask = _subjectResourceRepository.GetSubjectsForReferencedPartyResources(ct);
        var metadataTask = _accessManagementMetadata.GetMetadata(ct);
        var resourceInformationByResourceTask = _resourceRegistry.GetResourceInformation(ct);
        var ownerInfoByOrgNumberTask = _serviceOwnerNameRegistry.GetAllServiceOwnerInfo(ct);
        var minimumAuthenticationLevelsTask = _resourcePolicyInformationRepository.GetMinimumAuthenticationLevels(ct);

        await Task.WhenAll(
            subjectsByResourceTask,
            metadataTask,
            resourceInformationByResourceTask,
            ownerInfoByOrgNumberTask,
            minimumAuthenticationLevelsTask
        );

        var subjectsByResource = await subjectsByResourceTask;
        var metadata = await metadataTask;
        var resourceInformationByResource = await resourceInformationByResourceTask;
        var ownerInfoByOrgNumber = await ownerInfoByOrgNumberTask;
        var minimumAuthenticationLevels = await minimumAuthenticationLevelsTask;

        return serviceResources
            .Select(resource => CreateItem(
                    resource,
                    subjectsByResource,
                    metadata,
                    resourceInformationByResource,
                    ownerInfoByOrgNumber,
                    minimumAuthenticationLevels,
                    languages
                )
            )
            .ToList();
    }

    private ServiceResourceMetadataItemDto CreateItem(
        string serviceResource,
        SubjectsForReferencedPartyResources subjects,
        AccessManagementMetadata metadata,
        IReadOnlyDictionary<string, ServiceResourceInformation> resourceInformationByResource,
        IReadOnlyDictionary<string, ServiceOwnerInfo> ownerInfoByOrgNumber,
        IReadOnlyDictionary<string, MinimumAuthenticationLevels> minimumAuthenticationLevels,
        IReadOnlyList<string>? langauges
    )
    {
        var resourceId = StripResourcePrefix(serviceResource);

        resourceInformationByResource.TryGetValue(serviceResource, out var resourceInformation);
        ownerInfoByOrgNumber.TryGetValue(resourceInformation?.OwnerOrgNumber ?? string.Empty, out var ownerInfo);

        var ownerCode = !string.IsNullOrWhiteSpace(ownerInfo?.ShortName)
            ? ownerInfo.ShortName
            : resourceInformation?.OwnOrgShortName ?? string.Empty;

        var rolesForService = subjects.RolesByResource.GetValueOrDefault(serviceResource) ?? [];
        var accessPackagesForService = subjects.AccessPackagesByResource.GetValueOrDefault(serviceResource) ?? [];

        return new ServiceResourceMetadataItemDto
        {
            ServiceResource = new ServiceResourceMetadataServiceResourceDto
            {
                Id = resourceId,
                ResourceType = resourceInformation?.ResourceType ?? string.Empty,
                Status = resourceInformation?.Status ?? string.Empty,
                IsDelegable = resourceInformation?.Delegable ?? false,
                MinimumAuthenticationLevel = minimumAuthenticationLevels.GetValueOrDefault(
                        serviceResource,
                        ServiceResourceMinimumAuthenticationLevelResolver.DefaultMinimumAuthenticationLevel
                    )
                    .AuthenticationLevel,
                Name = ResourceLocalizationMapper.ToLocalizationDtos(
                    localizations: resourceInformation?.DisplayName,
                    languages: langauges,
                    fallback: resourceId
                ),
                Links = new LinkDto { Metadata = _metadataLinkProvider.GetServiceResourceMetadataLink(resourceId) }
            },
            Roles = rolesForService
                .Select(x => metadata.RolesBySubject.GetValueOrDefault(x))
                .OfType<AccessManagementRoleMetadata>()
                .DistinctBy(x => x.Urn, StringComparer.OrdinalIgnoreCase)
                .Select(x => new ServiceResourceMetadataRoleDto
                {
                    Urn = x.Urn,
                    Name = x.Name.Pruned(langauges),
                    Links = new LinkDto { Metadata = x.Link }
                }).ToList(),
            AccessPackages = accessPackagesForService
                .Select(x => metadata.AccessPackagesBySubject.GetValueOrDefault(x))
                .OfType<AccessManagementAccessPackageMetadata>()
                .DistinctBy(x => x.Urn, StringComparer.OrdinalIgnoreCase)
                .Select(x => new ServiceResourceMetadataAccessPackageDto
                {
                    Urn = x.Urn,
                    Name = x.Name.Pruned(langauges),
                    Links = new LinkDto { Metadata = x.Link }
                }).ToList(),
            ServiceOwner = new ServiceResourceMetadataServiceOwnerDto
            {
                OrgNumber = resourceInformation?.OwnerOrgNumber ?? string.Empty,
                Code = ownerCode,
                Name = ResourceLocalizationMapper.ToLocalizationDtos(
                    localizations: ownerInfo?.DisplayName,
                    languages: langauges,
                    fallback: ownerCode
                ),
            }
        };
    }

    private static string StripResourcePrefix(string serviceResource)
        => serviceResource.StartsWith(Constants.ServiceResourcePrefix, StringComparison.OrdinalIgnoreCase)
            ? serviceResource[Constants.ServiceResourcePrefix.Length..]
            : serviceResource;
}
