using Digdir.Domain.Dialogporten.Application.Common;
using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using static System.StringComparer;
using Constants = Digdir.Domain.Dialogporten.Domain.Common.Constants;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

public interface IServiceResourceMetadataItemBuilder
{
    /// <summary>
    /// Builds enriched service resource metadata items for the given (full URN) resources.
    /// </summary>
    Task<IReadOnlyList<ServiceResourceMetadataItemDto>> BuildCatalogueItems(
        AuthorizedServiceResources authorizedServiceResources,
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
    private readonly IPartyResourceReferenceRepository _partyResourceReferenceRepository;

    public ServiceResourceMetadataItemBuilder(
        ISubjectResourceRepository subjectResourceRepository,
        IResourceRegistry resourceRegistry,
        IServiceOwnerNameRegistry serviceOwnerNameRegistry,
        IResourcePolicyInformationRepository resourcePolicyInformationRepository,
        IAccessManagementMetadata accessManagementMetadata,
        IMetadataLinkProvider metadataLinkProvider,
        IPartyResourceReferenceRepository partyResourceReferenceRepository)
    {
        ArgumentNullException.ThrowIfNull(subjectResourceRepository);
        ArgumentNullException.ThrowIfNull(resourceRegistry);
        ArgumentNullException.ThrowIfNull(serviceOwnerNameRegistry);
        ArgumentNullException.ThrowIfNull(resourcePolicyInformationRepository);
        ArgumentNullException.ThrowIfNull(accessManagementMetadata);
        ArgumentNullException.ThrowIfNull(metadataLinkProvider);
        ArgumentNullException.ThrowIfNull(partyResourceReferenceRepository);

        _subjectResourceRepository = subjectResourceRepository;
        _resourceRegistry = resourceRegistry;
        _serviceOwnerNameRegistry = serviceOwnerNameRegistry;
        _resourcePolicyInformationRepository = resourcePolicyInformationRepository;
        _accessManagementMetadata = accessManagementMetadata;
        _metadataLinkProvider = metadataLinkProvider;
        _partyResourceReferenceRepository = partyResourceReferenceRepository;
    }

    public async Task<IReadOnlyList<ServiceResourceMetadataItemDto>> BuildCatalogueItems(
        AuthorizedServiceResources authorizedServiceResources,
        IReadOnlyList<string>? languages,
        CancellationToken ct)
    {
        if (authorizedServiceResources is { IncludeFullCatalogue: false, ResourceUrns.Count: 0 }) return [];

        var referencedResources = await _partyResourceReferenceRepository.GetReferencedResources(ct);
        var serviceResources = authorizedServiceResources.IncludeFullCatalogue
            ? referencedResources
            : [.. referencedResources.Intersect(authorizedServiceResources.ResourceUrns, OrdinalIgnoreCase)];

        if (serviceResources.Count == 0) return [];

        var subjectsByResourceTask = _subjectResourceRepository.GetSubjectsForReferencedPartyResources(ct);
        var metadataTask = _accessManagementMetadata.GetMetadata(ct);
        var resourceInformationByResourceTask = _resourceRegistry.GetResourceInformation(ct);
        var ownerInfoByOrgNumberTask = _serviceOwnerNameRegistry.GetServiceOwnerInfo(ct);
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
            .OrderBy(item => GetSortName(item.ServiceResource.Name), CurrentCultureIgnoreCase)
            .ThenBy(item => item.ServiceResource.Id, OrdinalIgnoreCase)
            .ToList();
    }

    private ServiceResourceMetadataItemDto CreateItem(
        string serviceResource,
        SubjectsForReferencedPartyResources subjects,
        AccessManagementMetadata metadata,
        IReadOnlyDictionary<string, ServiceResourceInformation> resourceInformationByResource,
        IReadOnlyDictionary<string, ServiceOwnerInfo> ownerInfoByOrgNumber,
        IReadOnlyDictionary<string, MinimumAuthenticationLevels> minimumAuthenticationLevels,
        IReadOnlyList<string>? languages
    )
    {
        var resourceId = StripResourcePrefix(serviceResource);

        resourceInformationByResource.TryGetValue(serviceResource, out var resourceInformation);

        var ownerOrgNumber = resourceInformation?.OwnerOrgNumber;
        var ownerInfo = ownerOrgNumber is not null
            ? ownerInfoByOrgNumber.GetValueOrDefault(ownerOrgNumber)
            : null;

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
                    languages: languages,
                    fallback: resourceId
                ),
                Links = new LinkDto { Metadata = _metadataLinkProvider.GetServiceResourceMetadataLink(resourceId) }
            },
            Roles = rolesForService
                .Select(x => metadata.RolesBySubject.GetValueOrDefault(x))
                .OfType<AccessManagementRoleMetadata>()
                .DistinctBy(x => x.Urn, OrdinalIgnoreCase)
                .Select(x => new ServiceResourceMetadataRoleDto
                {
                    Urn = x.Urn,
                    Name = x.Name.PrunedCopy(languages),
                    Links = new LinkDto { Metadata = x.Link }
                })
                .OrderBy(role => GetSortName(role.Name), CurrentCultureIgnoreCase)
                .ToList(),
            AccessPackages = accessPackagesForService
                .Select(x => metadata.AccessPackagesBySubject.GetValueOrDefault(x))
                .OfType<AccessManagementAccessPackageMetadata>()
                .DistinctBy(x => x.Urn, OrdinalIgnoreCase)
                .Select(x => new ServiceResourceMetadataAccessPackageDto
                {
                    Urn = x.Urn,
                    Name = x.Name.PrunedCopy(languages),
                    Links = new LinkDto { Metadata = x.Link }
                })
                .OrderBy(role => GetSortName(role.Name), CurrentCultureIgnoreCase)
                .ToList(),
            ServiceOwner = new ServiceResourceMetadataServiceOwnerDto
            {
                OrgNumber = ownerOrgNumber ?? string.Empty,
                Code = ownerCode,
                Name = ResourceLocalizationMapper.ToLocalizationDtos(
                    localizations: ownerInfo?.DisplayName,
                    languages: languages,
                    fallback: ownerCode
                ),
            }
        };
    }

    private static string StripResourcePrefix(string serviceResource)
        => serviceResource.StartsWith(Constants.ServiceResourcePrefix, StringComparison.OrdinalIgnoreCase)
            ? serviceResource[Constants.ServiceResourcePrefix.Length..]
            : serviceResource;

    /// <summary>
    /// The display name to sort a localized name list by: prefers nb, then en, then the first entry, then empty.
    /// </summary>
    private static string GetSortName(List<LocalizationDto> localizations) =>
        localizations.FirstOrDefault(x => x.LanguageCode is "nb")?.Value
        ?? localizations.FirstOrDefault(x => x.LanguageCode is "en")?.Value
        ?? localizations.FirstOrDefault()?.Value
        ?? string.Empty;
}
