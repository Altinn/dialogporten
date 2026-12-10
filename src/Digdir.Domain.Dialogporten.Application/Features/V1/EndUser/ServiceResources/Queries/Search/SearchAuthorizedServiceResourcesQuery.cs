using Digdir.Domain.Dialogporten.Application.Common.Behaviours.FeatureMetric;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Mediator;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.ServiceResources.Queries.Search;

public sealed class SearchAuthorizedServiceResourcesQuery : IRequest<SearchAuthorizedServiceResourcesDto>, IFeatureMetricServiceResourceIgnoreRequest
{
    public List<AcceptedLanguage>? AcceptedLanguages { get; set; }

    /// <summary>
    /// Optional party URN filter. Parties not in the caller's authorized set are silently dropped.
    /// </summary>
    public string[]? Parties { get; set; }
}

internal sealed class SearchAuthorizedServiceResourcesQueryHandler
    : IRequestHandler<SearchAuthorizedServiceResourcesQuery, SearchAuthorizedServiceResourcesDto>
{
    private readonly IAuthorizedServiceResourcesProvider _authorizedServiceResourcesProvider;
    private readonly IServiceResourceMetadataCatalogueBuilder _catalogueBuilder;

    public SearchAuthorizedServiceResourcesQueryHandler(
        IAuthorizedServiceResourcesProvider authorizedServiceResourcesProvider,
        IServiceResourceMetadataCatalogueBuilder catalogueBuilder)
    {
        ArgumentNullException.ThrowIfNull(authorizedServiceResourcesProvider);
        ArgumentNullException.ThrowIfNull(catalogueBuilder);

        _authorizedServiceResourcesProvider = authorizedServiceResourcesProvider;
        _catalogueBuilder = catalogueBuilder;
    }

    public async ValueTask<SearchAuthorizedServiceResourcesDto> Handle(
        SearchAuthorizedServiceResourcesQuery request,
        CancellationToken cancellationToken)
    {
        // Per-caller authorized + referenced resources (bounded, cached). For callers authorized to a very large
        // number of parties on an unfiltered request, the provider signals the full catalogue should be returned
        // instead (the expensive per-party union is skipped).
        var resources = await _authorizedServiceResourcesProvider.GetAuthorizedServiceResources(
            request.Parties,
            cancellationToken
        );

        var languages = request.AcceptedLanguages?.GetPrioritizedLanguages();
        var items = await _catalogueBuilder.BuildCatalogueItems(resources, languages, cancellationToken);

        return Mapper.Map(items, resources.IncludeFullCatalogue ? true : null);
    }
}
