using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

public sealed class IdentifierLookupServiceOwnerDto
{
    public required string OrgNumber { get; set; }
    public required string Code { get; set; }
    public List<LocalizationDto> Name { get; set; } = [];
}
