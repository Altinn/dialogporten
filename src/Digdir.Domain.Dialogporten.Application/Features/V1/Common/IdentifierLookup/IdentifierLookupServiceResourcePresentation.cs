using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

/// <summary>
/// Service resource presentation values shared by the end user and service owner lookup responses.
/// </summary>
internal sealed record IdentifierLookupServiceResourcePresentation(
    string Id,
    List<LocalizationDto> Name,
    bool IsDelegable,
    MinimumAuthenticationLevels MinimumAuthenticationLevels);
