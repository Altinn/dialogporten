using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.ServiceResources.Queries.Search;

public static class Mapper
{
    public static SearchAuthorizedServiceResourcesDto Map(
        IReadOnlyList<ServiceResourceMetadataItemDto> items,
        bool? isFallback
    )
        => new()
        {
            Items = items,
            IsFullCatalogueFallback = isFallback
        };
}
