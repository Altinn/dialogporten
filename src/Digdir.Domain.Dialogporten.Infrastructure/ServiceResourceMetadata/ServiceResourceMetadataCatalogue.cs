using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

namespace Digdir.Domain.Dialogporten.Infrastructure.ServiceResourceMetadata;

/// <summary>
/// Builds the caller-independent, all-language service-resource metadata catalogue once and caches it as a
/// single low-cardinality entry. Both the public-catalogue query and the authorized-resources query select
/// from this, so the expensive per-resource metadata construction runs once per cache window instead of on
/// every request.
/// </summary>
internal sealed class ServiceResourceMetadataCatalogue : IServiceResourceMetadataCatalogue
{
    private readonly IServiceResourceMetadataItemBuilder _serviceResourceMetadataItemBuilder;
    private readonly IPartyResourceReferenceRepository _partyResourceReferenceRepository;

    public ServiceResourceMetadataCatalogue(
        IServiceResourceMetadataItemBuilder serviceResourceMetadataItemBuilder,
        IPartyResourceReferenceRepository partyResourceReferenceRepository)
    {
        _serviceResourceMetadataItemBuilder = serviceResourceMetadataItemBuilder;
        _partyResourceReferenceRepository = partyResourceReferenceRepository;
    }

    public async Task<IReadOnlyList<ServiceResourceMetadataItemDto>> GetEntries(
        AuthorizedServiceResources resources,
        IReadOnlyList<string>? languages,
        CancellationToken cancellationToken)
    {
        var referencedResources = resources.IncludeFullCatalogue
            ? await _partyResourceReferenceRepository.GetReferencedResources(cancellationToken)
            : resources.ResourceUrns;

        var items = await _serviceResourceMetadataItemBuilder.BuildItems(
            referencedResources,
            languages,
            cancellationToken
        );

        return items
            .OrderBy(item => GetSortName(item.ServiceResource.Name), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.ServiceResource.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The display name to sort a localized name list by: prefers nb, then en, then the first entry, then empty.
    /// Used both when building the all-language catalogue and when re-sorting per-request pruned copies, so the
    /// two stay consistent.
    /// </summary>
    private static string GetSortName(List<LocalizationDto> localizations) =>
        localizations.FirstOrDefault(x => x.LanguageCode is "nb")?.Value
        ?? localizations.FirstOrDefault(x => x.LanguageCode is "en")?.Value
        ?? localizations.FirstOrDefault()?.Value
        ?? string.Empty;
}
