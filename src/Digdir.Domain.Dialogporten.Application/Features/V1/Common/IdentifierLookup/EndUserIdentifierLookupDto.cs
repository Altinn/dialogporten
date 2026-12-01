namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

public sealed class EndUserIdentifierLookupDto : IdentifierLookupDto<EndUserIdentifierLookupServiceResourceDto>
{
    public required IdentifierLookupAuthorizationEvidenceDto AuthorizationEvidence { get; set; }
}

public sealed class EndUserIdentifierLookupServiceResourceDto : IdentifierLookupServiceResourceDto;
