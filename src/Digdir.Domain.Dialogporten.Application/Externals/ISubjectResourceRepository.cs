using System.Text.RegularExpressions;
using Digdir.Domain.Dialogporten.Domain.SubjectResources;
using Digdir.Library.Entity.Abstractions.Features.Identifiable;

namespace Digdir.Domain.Dialogporten.Application.Externals;

public interface ISubjectResourceRepository
{
    Task<Dictionary<string, List<string>>> GetSubjectsByResource(
        IReadOnlyCollection<string> resources,
        CancellationToken cancellationToken);

    Task<SubjectsForReferencedPartyResources> GetSubjectsForReferencedPartyResources(CancellationToken cancellationToken);

    Task<int> Merge(List<MergableSubjectResource> subjectResource, CancellationToken cancellationToken = default);
    Task<DateTimeOffset> GetLastUpdatedAt(TimeSpan? timeSkew = null, CancellationToken cancellationToken = default);
}

public sealed record SubjectsForReferencedPartyResources(
    IReadOnlyDictionary<string, IReadOnlyList<string>> RoleSubjectsByResource,
    IReadOnlyDictionary<string, IReadOnlyList<string>> AccessPackageSubjectsByResource
);

public sealed class MergableSubjectResource : SubjectResource
{
    public bool IsDeleted { get; set; }
}

public static partial class SubjectResourceExtensions
{
    public static MergableSubjectResource ToMergeableSubjectResource(this UpdatedSubjectResource subjectResource, DateTimeOffset createdAt)
    {
        return new MergableSubjectResource
        {
            Id = IdentifiableExtensions.CreateVersion7(),
            // Remove whitespace to workaround https://github.com/Altinn/altinn-resource-registry/issues/596
            Subject = AllWhitespaceRegex().Replace(subjectResource.SubjectUrn.ToString(), ""),
            Resource = AllWhitespaceRegex().Replace(subjectResource.ResourceUrn.ToString(), ""),
            CreatedAt = createdAt.ToUniversalTime(),
            UpdatedAt = subjectResource.UpdatedAt.ToUniversalTime(),
            IsDeleted = subjectResource.Deleted
        };
    }

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex AllWhitespaceRegex();
}
