using System.Text.Json.Serialization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

public sealed class ServiceOwnerIdentifierLookupDto : IdentifierLookupDto<ServiceOwnerIdentifierLookupServiceResourceDto>
{
    [JsonPropertyOrder(100)] // Make sure we get placed after "Title"
    public List<LocalizationDto>? NonSensitiveTitle { get; set; }
}

public sealed class ServiceOwnerIdentifierLookupServiceResourceDto : IdentifierLookupServiceResourceDto
{
    public int? MinimumSystemUserAuthenticationLevel { get; set; }
}
