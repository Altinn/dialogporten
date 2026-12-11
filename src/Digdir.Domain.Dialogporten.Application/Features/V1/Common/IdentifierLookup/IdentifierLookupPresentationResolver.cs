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
    private readonly IServiceResourceMinimumAuthenticationLevelResolver _serviceResourceMinimumAuthenticationLevelResolver;
    private readonly IServiceOwnerNameRegistry _serviceOwnerNameRegistry;

    public IdentifierLookupPresentationResolver(
        IResourceRegistry resourceRegistry,
        IServiceResourceMinimumAuthenticationLevelResolver serviceResourceMinimumAuthenticationLevelResolver,
        IServiceOwnerNameRegistry serviceOwnerNameRegistry)
    {
        ArgumentNullException.ThrowIfNull(resourceRegistry);
        ArgumentNullException.ThrowIfNull(serviceResourceMinimumAuthenticationLevelResolver);
        ArgumentNullException.ThrowIfNull(serviceOwnerNameRegistry);

        _resourceRegistry = resourceRegistry;
        _serviceResourceMinimumAuthenticationLevelResolver = serviceResourceMinimumAuthenticationLevelResolver;
        _serviceOwnerNameRegistry = serviceOwnerNameRegistry;
    }

    /// <summary>
    /// Fetches presentation metadata and applies fallback and language pruning.
    /// </summary>
    public async Task<(IdentifierLookupServiceResourcePresentation ServiceResource, IdentifierLookupServiceOwnerDto ServiceOwner)> Resolve(
        string serviceResource,
        string orgCode,
        IReadOnlyList<string>? languages,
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
        var minimumAuthenticationLevels = await _serviceResourceMinimumAuthenticationLevelResolver
            .GetMinimumAuthenticationLevel(serviceResource, cancellationToken);

        serviceResourceName.PruneLocalizations(languages);
        serviceOwnerName.PruneLocalizations(languages);

        return (
            new IdentifierLookupServiceResourcePresentation(
                resourceId,
                serviceResourceName,
                resourceInfo?.Delegable ?? false,
                minimumAuthenticationLevels),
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
