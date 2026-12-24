using Digdir.Domain.Dialogporten.Domain.SubjectResources;
using Digdir.Library.Entity.Abstractions.Features.Identifiable;

namespace Digdir.Domain.Dialogporten.Application.Externals;

public interface ISubjectResourceRepository
{
    Task<Dictionary<string, List<string>>> GetSubjectsByResource(
        IReadOnlyCollection<string> resources,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetSubjectsForReferencedPartyResources(CancellationToken cancellationToken);

    Task<int> Merge(List<MergableSubjectResource> subjectResource, CancellationToken cancellationToken = default);
    Task<DateTimeOffset?> GetLastUpdatedAt(CancellationToken cancellationToken = default);
    Task<DateTimeOffset?> GetSyncCursor(CancellationToken cancellationToken = default);
    Task AdvanceSyncCursor(DateTimeOffset cursor, CancellationToken cancellationToken = default);
    Task InvalidateReferencedPartyResourcesCache(CancellationToken cancellationToken);
}

public sealed class MergableSubjectResource : SubjectResource
{
    public bool IsDeleted { get; set; }
}

public static class SubjectResourceExtensions
{
    public static MergableSubjectResource ToMergeableSubjectResource(this UpdatedSubjectResource subjectResource, DateTimeOffset createdAt)
    {
        return new MergableSubjectResource
        {
            Id = IdentifiableExtensions.CreateVersion7(),
            Subject = subjectResource.SubjectUrn,
            Resource = subjectResource.ResourceUrn,
            CreatedAt = createdAt.ToUniversalTime(),
            UpdatedAt = subjectResource.UpdatedAt.ToUniversalTime(),
            IsDeleted = subjectResource.Deleted
        };
    }
}
