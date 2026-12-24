using Digdir.Domain.Dialogporten.Application.Common.Behaviours.FeatureMetric;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Externals;
using Mediator;
using Microsoft.Extensions.Logging;
using OneOf;
using OneOf.Types;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.ResourceRegistry.Commands.SyncSubjectMap;

public sealed class SyncSubjectMapCommand : IRequest<SyncSubjectMapResult>, IFeatureMetricServiceResourceIgnoreRequest
{
    public DateTimeOffset? Since { get; set; }
    public int? BatchSize { get; set; }
}

[GenerateOneOf]
public sealed partial class SyncSubjectMapResult : OneOfBase<Success, ValidationError>;

internal sealed partial class SyncSubjectMapCommandHandler : IRequestHandler<SyncSubjectMapCommand, SyncSubjectMapResult>
{
    private const int DefaultBatchSize = 1000;
    private readonly IResourceRegistry _resourceRegistry;
    private readonly ISubjectResourceRepository _subjectResourceRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SyncSubjectMapCommandHandler> _logger;

    public SyncSubjectMapCommandHandler(
        IResourceRegistry resourceRegistry,
        ISubjectResourceRepository subjectResourceRepository,
        IUnitOfWork unitOfWork,
        ILogger<SyncSubjectMapCommandHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(resourceRegistry);
        ArgumentNullException.ThrowIfNull(subjectResourceRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(logger);

        _resourceRegistry = resourceRegistry;
        _subjectResourceRepository = subjectResourceRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async ValueTask<SyncSubjectMapResult> Handle(SyncSubjectMapCommand request, CancellationToken cancellationToken)
    {
        var since = await GetSince(request, cancellationToken);

        LogFetchingUpdatedSubjectResourcesSince(since);

        var mergeCount = 0;

        try
        {
            var syncTime = DateTimeOffset.Now;
            DateTimeOffset? cursor = null;

            await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);
            await foreach (var resourceBatch in _resourceRegistry
                .GetUpdatedSubjectResources(since, request.BatchSize ?? DefaultBatchSize, cancellationToken))
            {
                var mergeableSubjectResources = resourceBatch
                    .Select(x => x.ToMergeableSubjectResource(syncTime))
                    .ToList();

                var batchMergeCount = await _subjectResourceRepository.Merge(mergeableSubjectResources, cancellationToken);
                LogSubjectResourcesAddedToTransaction(batchMergeCount);
                mergeCount += batchMergeCount;

                cursor = mergeableSubjectResources
                    .Select(x => (DateTimeOffset?)x.UpdatedAt)
                    .Append(cursor)
                    .Max();
            }

            if (cursor is not null)
            {
                await _subjectResourceRepository.AdvanceSyncCursor(cursor.Value, cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to sync subject-resources. Rolling back transaction.");
            throw;
        }

        if (mergeCount > 0)
        {
            LogSuccessfullySyncedSubjectResources(mergeCount);
            await _subjectResourceRepository.InvalidateReferencedPartyResourcesCache(CancellationToken.None);
        }
        else
        {
            _logger.LogInformation("Subject-resources are already up to date.");
        }

        return new Success();
    }

    private async ValueTask<DateTimeOffset> GetSince(SyncSubjectMapCommand request, CancellationToken cancellationToken)
    {
        if (request.Since.HasValue) return request.Since.Value;
        // Fall back to the newest row until the first sync has stored a cursor
        var lastUpdatedAt = await _subjectResourceRepository.GetSyncCursor(cancellationToken)
            ?? await _subjectResourceRepository.GetLastUpdatedAt(cancellationToken);
        if (lastUpdatedAt == null) return DateTimeOffset.MinValue;

        // In rare cases, a change in RR may be visible after its updatedAt. We add some overlap to capture all changes
        var window = TimeSpan.FromMinutes(5);
        return lastUpdatedAt.Value.Subtract(window);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fetching updated subject-resources since {LastUpdated:O}.")]
    private partial void LogFetchingUpdatedSubjectResourcesSince(DateTimeOffset lastUpdated);

    [LoggerMessage(Level = LogLevel.Information, Message = "{BatchMergeCount} subject-resources added to transaction.")]
    private partial void LogSubjectResourcesAddedToTransaction(int batchMergeCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully synced {UpdatedAmount} total subject-resources. Changes committed.")]
    private partial void LogSuccessfullySyncedSubjectResources(int updatedAmount);
}
