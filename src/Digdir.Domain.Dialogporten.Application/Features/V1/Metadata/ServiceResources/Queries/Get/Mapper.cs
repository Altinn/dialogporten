using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Metadata.ServiceResources.Queries.Get;

public static class Mapper
{
    public static GetServiceResourceMetadataDto Map(IReadOnlyList<ServiceResourceMetadataItemDto> items)
        => new() { Items = items };
}
