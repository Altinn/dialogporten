using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

public abstract class IdentifierLookupDto<TServiceResource>
    where TServiceResource : IdentifierLookupServiceResourceDto
{
    public Guid DialogId { get; set; }
    public required string InstanceRef { get; set; }
    public required string Party { get; set; }
    public required TServiceResource ServiceResource { get; set; }
    public required IdentifierLookupServiceOwnerDto ServiceOwner { get; set; }
    public List<LocalizationDto> Title { get; set; } = [];
}

public abstract class IdentifierLookupServiceResourceDto
{
    public required string Id { get; set; }
    public required bool IsDelegable { get; set; }
    public required int MinimumAuthenticationLevel { get; set; }
    public List<LocalizationDto> Name { get; set; } = [];
}

public sealed class IdentifierLookupServiceOwnerDto
{
    public required string OrgNumber { get; set; }
    public required string Code { get; set; }
    public List<LocalizationDto> Name { get; set; } = [];
}
