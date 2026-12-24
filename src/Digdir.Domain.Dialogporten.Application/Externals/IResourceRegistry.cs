namespace Digdir.Domain.Dialogporten.Application.Externals;

public interface IResourceRegistry
{
    Task<IReadOnlyCollection<ServiceResourceInformation>> GetResourceInformationForOrg(string orgNumber, CancellationToken cancellationToken);

    Task<ServiceResourceInformation?> GetResourceInformation(string serviceResourceId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, ServiceResourceInformation>> GetResourceInformation(
        IReadOnlyCollection<string> serviceResourceIds,
        CancellationToken cancellationToken);

    IAsyncEnumerable<List<UpdatedSubjectResource>> GetUpdatedSubjectResources(DateTimeOffset since, int batchSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<UpdatedResourcePolicyInformation>> GetUpdatedResourcePolicyInformation(DateTimeOffset since, int numberOfConcurrentRequests,
        CancellationToken cancellationToken);
}

public sealed record ServiceResourceInformation(
    string ResourceId,
    string ResourceType,
    string OwnerOrgNumber,
    string OwnOrgShortName,
    IReadOnlyList<ResourceLocalization> DisplayName,
    IReadOnlyList<ResourceLocalization> Description,
    bool Delegable,
    string Status)
{
    public static readonly ServiceResourceInformation Empty = new(
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        [],
        [],
        false,
        string.Empty);

    public string ResourceType { get; } = ResourceType.ToLowerInvariant();
    public string OwnerOrgNumber { get; } = OwnerOrgNumber.ToLowerInvariant();
    public string OwnOrgShortName { get; } = OwnOrgShortName.ToLowerInvariant();
    public string ResourceId { get; } = ResourceId.ToLowerInvariant();
    public string Status { get; } = Status.ToLowerInvariant();
}

public sealed record ResourceLocalization(string LanguageCode, string Value);


public sealed record UpdatedSubjectResource(string SubjectUrn, string ResourceUrn, DateTimeOffset UpdatedAt, bool Deleted);
public sealed record UpdatedResourcePolicyInformation(Uri ResourceUrn, int MinimumAuthenticationLevel, int? MinimumSystemUserLevelAuthenticationLevel, DateTimeOffset UpdatedAt);
