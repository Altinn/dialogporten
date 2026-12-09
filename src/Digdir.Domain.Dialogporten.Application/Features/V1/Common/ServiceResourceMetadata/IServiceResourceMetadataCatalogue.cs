using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

/// <summary>
/// Provides the caller-independent catalogue of all Dialogporten-referenced service resources, built once and
/// cached (the per-resource metadata DTO depends only on the resource id; only language pruning varies per
/// request). Both the public-catalogue query and the authorized-resources query select from this catalogue,
/// so the expensive metadata construction runs once per cache window instead of per request.
/// </summary>
public interface IServiceResourceMetadataCatalogue
{
    Task<IReadOnlyList<ServiceResourceMetadataItemDto>> GetEntries(
        AuthorizedServiceResources resources,
        IReadOnlyList<string>? languages,
        CancellationToken cancellationToken
    );
}
