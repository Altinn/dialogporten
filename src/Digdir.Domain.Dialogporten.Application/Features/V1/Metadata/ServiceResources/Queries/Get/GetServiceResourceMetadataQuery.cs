using Digdir.Domain.Dialogporten.Application.Common.Behaviours.FeatureMetric;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Mediator;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Metadata.ServiceResources.Queries.Get;

public sealed class GetServiceResourceMetadataQuery : IRequest<GetServiceResourceMetadataDto>, IFeatureMetricServiceResourceIgnoreRequest
{
    public List<AcceptedLanguage>? AcceptedLanguages { get; set; }
}

internal sealed class GetServiceResourceMetadataQueryHandler : IRequestHandler<GetServiceResourceMetadataQuery, GetServiceResourceMetadataDto>
{
    private readonly IServiceResourceMetadataCatalogueBuilder _catalogueBuilder;

    public GetServiceResourceMetadataQueryHandler(IServiceResourceMetadataCatalogueBuilder catalogueBuilder)
    {
        ArgumentNullException.ThrowIfNull(catalogueBuilder);
        _catalogueBuilder = catalogueBuilder;
    }

    public async ValueTask<GetServiceResourceMetadataDto> Handle(
        GetServiceResourceMetadataQuery request,
        CancellationToken cancellationToken)
    {
        var languages = request.AcceptedLanguages?.GetPrioritizedLanguages();
        var resources = new AuthorizedServiceResources(IncludeFullCatalogue: true, ResourceUrns: []);
        var items = await _catalogueBuilder.BuildCatalogueItems(resources, languages, cancellationToken);
        return Mapper.Map(items);
    }
}
