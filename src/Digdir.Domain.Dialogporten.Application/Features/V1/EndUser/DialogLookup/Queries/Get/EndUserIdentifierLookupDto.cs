using Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.DialogLookup.Queries.Get;

public sealed class EndUserIdentifierLookupDto
{
    public Guid DialogId { get; set; }
    public required string InstanceRef { get; set; }
    public required string Party { get; set; }
    public required EndUserIdentifierLookupServiceResourceDto ServiceResource { get; set; }
    public required IdentifierLookupServiceOwnerDto ServiceOwner { get; set; }
    public List<LocalizationDto> Title { get; set; } = [];
    public required IdentifierLookupAuthorizationEvidenceDto AuthorizationEvidence { get; set; }
}

public sealed class EndUserIdentifierLookupServiceResourceDto
{
    public required string Id { get; set; }
    public required bool IsDelegable { get; set; }
    public required int MinimumAuthenticationLevel { get; set; }
    public List<LocalizationDto> Name { get; set; } = [];
}
