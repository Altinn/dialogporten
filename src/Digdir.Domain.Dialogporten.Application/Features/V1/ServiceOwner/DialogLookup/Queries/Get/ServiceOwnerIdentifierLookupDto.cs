using Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.DialogLookup.Queries.Get;

public sealed class ServiceOwnerIdentifierLookupDto
{
    public Guid DialogId { get; set; }
    public required string InstanceRef { get; set; }
    public required string Party { get; set; }
    public required ServiceOwnerIdentifierLookupServiceResourceDto ServiceResource { get; set; }
    public required IdentifierLookupServiceOwnerDto ServiceOwner { get; set; }
    public List<LocalizationDto> Title { get; set; } = [];
    public List<LocalizationDto>? NonSensitiveTitle { get; set; }
}

public sealed class ServiceOwnerIdentifierLookupServiceResourceDto
{
    public required string Id { get; set; }
    public required bool IsDelegable { get; set; }
    public required int MinimumAuthenticationLevel { get; set; }

    /// <summary>
    /// The minimum authentication level a system user needs for this service resource.
    /// It equals the general minimum level unless the resource policy sets a lower level for system users.
    /// </summary>
    public int? MinimumSystemUserAuthenticationLevel { get; set; }

    public List<LocalizationDto> Name { get; set; } = [];
}
