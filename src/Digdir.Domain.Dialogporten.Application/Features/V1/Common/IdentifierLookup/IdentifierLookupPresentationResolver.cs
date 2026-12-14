using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

/// <summary>
/// Resolves localized service resource and service owner presentation values for lookup responses.
/// </summary>
internal sealed class IdentifierLookupPresentationResolver : IIdentifierLookupPresentationResolver
{
    private readonly IResourceRegistry _resourceRegistry;
    private readonly IResourcePolicyInformationRepository _resourcePolicyInformationRepository;
    private readonly IServiceOwnerNameRegistry _serviceOwnerNameRegistry;

    public IdentifierLookupPresentationResolver(
        IResourceRegistry resourceRegistry,
        IServiceOwnerNameRegistry serviceOwnerNameRegistry,
        IResourcePolicyInformationRepository resourcePolicyInformationRepository)
    {
        ArgumentNullException.ThrowIfNull(resourceRegistry);
        ArgumentNullException.ThrowIfNull(serviceOwnerNameRegistry);
        ArgumentNullException.ThrowIfNull(resourcePolicyInformationRepository);

        _resourceRegistry = resourceRegistry;
        _serviceOwnerNameRegistry = serviceOwnerNameRegistry;
        _resourcePolicyInformationRepository = resourcePolicyInformationRepository;
    }

    /// <summary>
    /// Fetches presentation metadata and applies fallback and language pruning.
    /// </summary>
    public async Task<(IdentifierLookupServiceResourcePresentation ServiceResource, IdentifierLookupServiceOwnerDto ServiceOwner)> Resolve(
        string serviceResource,
        string orgCode,
        IReadOnlyList<string>? acceptedLanguages,
        CancellationToken cancellationToken)
    {
        var resourceInfo = await _resourceRegistry.GetResourceInformation(serviceResource, cancellationToken);

        var ownerOrgNumber = resourceInfo?.OwnerOrgNumber ?? string.Empty;
        var ownerCode = resourceInfo?.OwnOrgShortName ?? orgCode;

        var ownerInfo = string.IsNullOrWhiteSpace(ownerOrgNumber)
            ? null
            : await _serviceOwnerNameRegistry.GetServiceOwnerInfo(ownerOrgNumber, cancellationToken);

        if (!string.IsNullOrWhiteSpace(ownerInfo?.ShortName))
        {
            ownerCode = ownerInfo.ShortName;
        }

        var resourceId = StripPrefix(serviceResource);
        var serviceResourceName = ResourceLocalizationMapper.ToLocalizationDtos(resourceInfo?.DisplayName, resourceId);
        var serviceOwnerName = ResourceLocalizationMapper.ToLocalizationDtos(ownerInfo?.DisplayName, ownerCode);
        var minimumAuthenticationLevels = await _resourcePolicyInformationRepository
            .GetMinimumAuthenticationLevels(cancellationToken);
        var level = minimumAuthenticationLevels.GetMinimumAuthenticationLevel(serviceResource);

        serviceResourceName.PruneLocalizations(acceptedLanguages);
        serviceOwnerName.PruneLocalizations(acceptedLanguages);

        return (
            new IdentifierLookupServiceResourcePresentation(
                resourceId,
                serviceResourceName,
                resourceInfo?.Delegable ?? false,
                level),
            new IdentifierLookupServiceOwnerDto
            {
                OrgNumber = ownerOrgNumber,
                Code = ownerCode,
                Name = serviceOwnerName
            }
        );
    }

    private static string StripPrefix(string serviceResource)
        => serviceResource.StartsWith(Domain.Common.Constants.ServiceResourcePrefix, StringComparison.OrdinalIgnoreCase)
            ? serviceResource[Domain.Common.Constants.ServiceResourcePrefix.Length..]
            : serviceResource;

}
