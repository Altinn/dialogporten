using Digdir.Domain.Dialogporten.Application.Common;
using Digdir.Domain.Dialogporten.Application.Common.Behaviours.FeatureMetric;
using Digdir.Domain.Dialogporten.Application.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Common.Pagination;
using Digdir.Domain.Dialogporten.Application.Common.Pagination.Extensions;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Externals.Presentation;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Content;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common.Actors;
using Digdir.Domain.Dialogporten.Domain.Common;
using Digdir.Domain.Dialogporten.Domain.DialogEndUserContexts.Entities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Digdir.Domain.Dialogporten.Domain.Localizations;
using Mediator;
using OneOf;

#pragma warning disable CS0618 // Type or member is obsolete

namespace Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Search;

public sealed class SearchDialogQuery : SortablePaginationParameter<SearchDialogQueryOrderDefinition, DialogEntity>, IRequest<SearchDialogResult>, IFeatureMetricServiceResourceIgnoreRequest
{
    /// <summary>
    /// Filter by one or more service owner codes
    /// </summary>
    public List<string>? Org { get; init; }

    /// <summary>
    /// Filter by one or more service resources
    /// </summary>
    public List<string>? ServiceResource { get; set; }

    /// <summary>
    /// Filter by one or more owning parties
    /// </summary>
    public List<string>? Party { get; set; }

    /// <summary>
    /// Filter by one or more extended statuses
    /// </summary>
    public List<string>? ExtendedStatus { get; init; }

    /// <summary>
    /// Filter by external reference
    /// </summary>
    public string? ExternalReference { get; init; }

    /// <summary>
    /// Filter by status
    /// </summary>
    public List<DialogStatus.Values>? Status { get; init; }

    /// <summary>
    /// Only return dialogs created after this date
    /// </summary>
    public DateTimeOffset? CreatedAfter { get; set; }

    /// <summary>
    /// Only return dialogs created before this date
    /// </summary>
    public DateTimeOffset? CreatedBefore { get; set; }

    /// <summary>
    /// Only return dialogs updated after this date
    /// </summary>
    public DateTimeOffset? UpdatedAfter { get; set; }

    /// <summary>
    /// Only return dialogs updated before this date
    /// </summary>
    public DateTimeOffset? UpdatedBefore { get; set; }

    /// <summary>
    /// Only return dialogs with content updated after this date.
    /// </summary>
    /// <remarks>
    /// For free-text search (<see cref="Search"/>) this is the only date filter that limits how much the
    /// search has to scan, so it is the recommended way to narrow a broad search. A broad term without a
    /// <see cref="ContentUpdatedAfter"/> bound may exceed the server-side time limit and return 422; the
    /// other date filters (including <see cref="ContentUpdatedBefore"/>, <see cref="CreatedAfter"/> and
    /// <see cref="UpdatedAfter"/>) do not have this effect.
    /// </remarks>
    public DateTimeOffset? ContentUpdatedAfter { get; set; }

    /// <summary>
    /// Only return dialogs with content updated before this date
    /// </summary>
    public DateTimeOffset? ContentUpdatedBefore { get; set; }

    /// <summary>
    /// Only return dialogs that have content that has/hasn't been seen.
    /// If null, no filtering is applied
    /// If true, returns dialogs that have been seen
    /// If false, returns dialogs that have not been seen
    ///
    /// A dialog's content is considered seen if:
    /// - It has been visited by the GET .../dialogs/{dialogId} endpoint since the last content update, and
    /// - It does not have a system label MarkedAsUnopened.
    /// </summary>
    public bool? IsContentSeen { get; set; }

    /// <summary>
    /// Only return dialogs with due date after this date
    /// </summary>
    public DateTimeOffset? DueAfter { get; set; }

    /// <summary>
    /// Only return dialogs with due date before this date
    /// </summary>
    public DateTimeOffset? DueBefore { get; set; }

    /// <summary>
    /// Filter by process
    /// </summary>
    public string? Process { get; init; }

    /// <summary>
    /// Filter by Display state
    /// </summary>
    public List<SystemLabel.Values>? SystemLabel { get; set; }

    /// <summary>
    /// Whether to exclude API-only dialogs from the results. Defaults to false.
    /// </summary>
    public bool? ExcludeApiOnly { get; init; }

    /// <summary>
    /// Search string for free text search. Will attempt to fuzzily match in all free text fields in the aggregate
    /// </summary>
    public string? Search { get; set; }

    /// <summary>
    /// Limit free text search to texts with this language code, e.g. 'nb', 'en'. Culture codes will be normalized to neutral language codes (ISO 639). Default: search all culture codes
    /// </summary>
    public string? SearchLanguageCode
    {
        get;
        init => field = Localization.NormalizeCultureCode(value);
    }

    /// <summary>
    /// Accepted languages for localization filtering, sorted by preference
    /// </summary>
    public List<AcceptedLanguage>? AcceptedLanguages { get; set; }
}

[GenerateOneOf]
public sealed partial class SearchDialogResult : OneOfBase<PaginatedList<DialogDto>, ValidationError, Forbidden, DomainError>;

internal sealed class SearchDialogQueryHandler : IRequestHandler<SearchDialogQuery, SearchDialogResult>
{
    private readonly IClock _clock;
    private readonly IUserRegistry _userRegistry;
    private readonly IAltinnAuthorization _altinnAuthorization;
    private readonly IDialogSearchRepository _searchRepository;
    private readonly IUser _user;

    public SearchDialogQueryHandler(
        IClock clock,
        IUserRegistry userRegistry,
        IAltinnAuthorization altinnAuthorization,
        IDialogSearchRepository searchRepository,
        IUser user)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(userRegistry);
        ArgumentNullException.ThrowIfNull(altinnAuthorization);
        ArgumentNullException.ThrowIfNull(searchRepository);
        ArgumentNullException.ThrowIfNull(user);

        _clock = clock;
        _userRegistry = userRegistry;
        _altinnAuthorization = altinnAuthorization;
        _searchRepository = searchRepository;
        _user = user;
    }

    public async ValueTask<SearchDialogResult> Handle(SearchDialogQuery request, CancellationToken cancellationToken)
    {
        var authorizedResources = await _altinnAuthorization.GetAuthorizedResourcesForSearch(
            request.Party?.Select(x => x.ToLowerInvariant()).ToList() ?? [],
            request.ServiceResource ?? [],
            cancellationToken: cancellationToken);

        if (authorizedResources.HasNoAuthorizations)
        {
            return PaginatedList<DialogDto>.CreateEmpty(request);
        }

        PaginatedList<DialogEntity> dialogs;
        try
        {
            dialogs = await _searchRepository.GetDialogsAsEndUser(
                request.ToGetDialogsQuery(_clock.UtcNowOffset),
                authorizedResources,
                cancellationToken);
        }
        catch (SearchTermTooBroadException)
        {
            return new DomainError(new DomainFailure(
                nameof(SearchDialogQuery.Search),
                "The search matched too many dialogs to complete. Narrow it with a date range "
                + "(contentUpdatedAfter), fewer parties, or a service resource."));
        }

        var dialogIds = dialogs.Items
            .Select(x => x.Id)
            .ToArray();

        if (dialogIds.Length == 0)
        {
            return PaginatedList<DialogDto>.CreateEmpty(request);
        }

        var guiAttachmentCountByDialogIdTask = FetchGuiAttachmentCountByDialogId(dialogIds, cancellationToken);
        var contentByDialogIdTask = FetchContentByDialogId(dialogIds, cancellationToken);
        var endUserContextByDialogIdTask = FetchEndUserContextByDialogId(dialogIds, cancellationToken);
        var seenLogsByDialogIdTask = FetchSeenLogByDialogId(dialogIds, cancellationToken);
        var latestActivitiesByDialogIdTask = FetchLatestActivitiesByDialogId(dialogIds, cancellationToken);
        await Task.WhenAll(
            guiAttachmentCountByDialogIdTask,
            contentByDialogIdTask,
            endUserContextByDialogIdTask,
            seenLogsByDialogIdTask,
            latestActivitiesByDialogIdTask);
        MaskActorIdentifiers(seenLogsByDialogIdTask.Result, latestActivitiesByDialogIdTask.Result);

        var localizationSets = Enumerable.Empty<List<LocalizationDto>>()
            .Concat(contentByDialogIdTask.Result.Values.Select(x => x.ExtendedStatus?.Value))
            .Concat(contentByDialogIdTask.Result.Values.Select(x => x.SenderName?.Value))
            .Concat(contentByDialogIdTask.Result.Values.Select(x => x.Summary?.Value))
            .Concat(contentByDialogIdTask.Result.Values.Select(x => x.Title.Value))
            .Concat(latestActivitiesByDialogIdTask.Result.Values.Select(x => x?.Description));

        var acceptedLanguages = request.AcceptedLanguages?.GetPrioritizedLanguages();
        foreach (var localizationSet in localizationSets)
        {
            localizationSet.PruneLocalizations(acceptedLanguages);
        }

        var result = dialogs.ConvertTo(dialog =>
        {
            return new DialogDto
            {
                Id = dialog.Id,
                Org = dialog.Org,
                ServiceResource = dialog.ServiceResource,
                ServiceResourceType = dialog.ServiceResourceType,
                Party = dialog.Party,
                Progress = dialog.Progress,
                Process = dialog.Process,
                PrecedingProcess = dialog.PrecedingProcess,
                GuiAttachmentCount = guiAttachmentCountByDialogIdTask.Result.GetValueOrDefault(dialog.Id),
                ExtendedStatus = dialog.ExtendedStatus,
                ExternalReference = dialog.ExternalReference,
                CreatedAt = dialog.CreatedAt,
                UpdatedAt = dialog.UpdatedAt,
                ContentUpdatedAt = dialog.ContentUpdatedAt,
                DueAt = dialog.DueAt,
                Status = dialog.StatusId,
                HasUnopenedContent = dialog.HasUnopenedContent,
                SystemLabel = endUserContextByDialogIdTask.Result[dialog.Id].SystemLabels
                    .FirstOrDefault(SystemLabel.DefaultArchiveBinGroup.Contains),
                IsApiOnly = dialog.IsApiOnly,
                FromServiceOwnerTransmissionsCount = dialog.FromServiceOwnerTransmissionsCount,
                FromPartyTransmissionsCount = dialog.FromPartyTransmissionsCount,
                LatestActivity = latestActivitiesByDialogIdTask.Result.GetValueOrDefault(dialog.Id),
                SeenSinceLastUpdate = seenLogsByDialogIdTask.Result
                    .GetValueOrDefault(dialog.Id)?
                    .Where(x => x.SeenAt >= dialog.UpdatedAt)
                    .GroupBy(x => x.SeenBy.ActorId)
                    .Select(g => g.OrderByDescending(x => x.SeenAt).First())
                    .ToList() ?? [],
                SeenSinceLastContentUpdate = seenLogsByDialogIdTask.Result
                    .GetValueOrDefault(dialog.Id)?
                    .Where(x => x.SeenAt >= dialog.ContentUpdatedAt)
                    .GroupBy(x => x.SeenBy.ActorId)
                    .Select(g => g.OrderByDescending(x => x.SeenAt).First())
                    .ToList() ?? [],
                IsContentSeen = dialog.IsSeenSinceLastContentUpdate && endUserContextByDialogIdTask
                    .Result[dialog.Id]
                    .SystemLabels.All(x => x != SystemLabel.Values.MarkedAsUnopened),
                EndUserContext = endUserContextByDialogIdTask.Result[dialog.Id],
                Content = contentByDialogIdTask.Result.GetValueOrDefault(dialog.Id),
            };
        });

        return result;
    }

    private static void MaskActorIdentifiers(Dictionary<Guid, List<DialogSeenLogDto>> seenLogsByDialogId, Dictionary<Guid, DialogActivityDto> latestActivitiesByDialogId)
    {
        foreach (var item in seenLogsByDialogId.Values
                     .SelectMany(x => x)
                     .Select(x => x.SeenBy)
                     .Concat(latestActivitiesByDialogId.Values
                         .Select(x => x.PerformedBy)))
        {
            item.ActorId = IdentifierMasker.GetMaybeMaskedIdentifier(item.ActorId);
        }
    }

    private async Task<Dictionary<Guid, DialogActivityDto>> FetchLatestActivitiesByDialogId(Guid[] dialogIds,
        CancellationToken cancellationToken)
    {
        var result = await _searchRepository.FetchLatestActivitiesByDialogId(dialogIds, cancellationToken);
        return result.ToDictionary(x => x.Key, x => new DialogActivityDto
        {
            Id = x.Value.ActivityId,
            CreatedAt = x.Value.CreatedAt,
            Type = x.Value.Type,
            ExtendedType = x.Value.ExtendedType,
            PerformedBy = new ActorDto
            {
                ActorId = x.Value.PerformedBy.ActorId,
                ActorName = x.Value.PerformedBy.ActorName,
                ActorType = x.Value.PerformedBy.ActorType
            },
            TransmissionId = x.Value.TransmissionId,
            Description = x.Value.Description
                .Select(l => new LocalizationDto
                {
                    LanguageCode = l.LanguageCode,
                    Value = l.Value
                })
                .ToList()
        });
    }

    private async Task<Dictionary<Guid, List<DialogSeenLogDto>>> FetchSeenLogByDialogId(Guid[] dialogIds,
        CancellationToken cancellationToken)
    {
        var currentUserId = _userRegistry.GetCurrentUserId().ExternalIdWithPrefix;
        var result = await _searchRepository.FetchSeenLogByDialogId(dialogIds, currentUserId, cancellationToken);
        return result.ToDictionary(x => x.Key, x => x.Value.Select(seenLog => new DialogSeenLogDto
        {
            SeenAt = seenLog.SeenAt,
            Id = seenLog.SeenLogId,
            IsCurrentEndUser = seenLog.IsCurrentEndUser,
            IsViaServiceOwner = seenLog.IsViaServiceOwner,
            SeenBy = new ActorDto
            {
                ActorType = seenLog.SeenBy.ActorType,
                ActorId = seenLog.SeenBy.ActorId,
                ActorName = seenLog.SeenBy.ActorName
            }
        }).ToList());
    }

    private async Task<Dictionary<Guid, DialogEndUserContextDto>> FetchEndUserContextByDialogId(Guid[] dialogIds,
        CancellationToken cancellationToken)
    {
        var result = await _searchRepository.FetchEndUserContextByDialogId(dialogIds, cancellationToken);
        return result.ToDictionary(x => x.Key, x => new DialogEndUserContextDto
        {
            Revision = x.Value.Revision,
            SystemLabels = x.Value.SystemLabels
        });
    }

    private async Task<Dictionary<Guid, ContentDto>> FetchContentByDialogId(Guid[] dialogIds, CancellationToken cancellationToken)
    {
        var userAuthLevel = _user.GetPrincipal().GetAuthenticationLevel();
        var systemUser = _user.GetPrincipal().TryGetSystemUserId(out _);
        var result = await _searchRepository.FetchContentByDialogId(dialogIds, userAuthLevel, systemUser, cancellationToken);
        return result.ToDictionary(x => x.Key, x => ToContentDto(x.Value));
        static ContentDto ToContentDto(DataContentDto dataContent)
        {
            return new ContentDto
            {
                Title = ToContentValueDto(dataContent.Title)!,
                Summary = ToContentValueDto(dataContent.Summary),
                ExtendedStatus = ToContentValueDto(dataContent.ExtendedStatus),
                SenderName = ToContentValueDto(dataContent.SenderName),
            };
        }
        static ContentValueDto? ToContentValueDto(DataContentValueDto? dataContent)
        {
            return dataContent is null ? null : new ContentValueDto
            {
                MediaType = dataContent.MediaType,
                Value = dataContent.Value.Select(ToLocalizationDto).ToList()
            };
        }
        static LocalizationDto ToLocalizationDto(DataLocalizationDto data)
        {
            return new LocalizationDto
            {
                LanguageCode = data.LanguageCode,
                Value = data.Value
            };
        }
    }

    private Task<Dictionary<Guid, int>> FetchGuiAttachmentCountByDialogId(Guid[] dialogIds,
        CancellationToken cancellationToken) => _searchRepository.FetchGuiAttachmentCountByDialogId(dialogIds, cancellationToken);
}

internal static class SearchDialogQueryExtensions
{
    public static GetDialogsQuery ToGetDialogsQuery(this SearchDialogQuery request, DateTimeOffset nowUtc)
    {
        return new GetDialogsQuery
        {
            VisibleAfter = nowUtc,
            ExpiresAfter = nowUtc,
            Deleted = false,
            OrderBy = request.OrderBy.DefaultIfNull(),
            ContinuationToken = request.ContinuationToken,
            Limit = request.Limit!.Value,
            ContentUpdatedAfter = request.ContentUpdatedAfter,
            ContentUpdatedBefore = request.ContentUpdatedBefore,
            IsContentSeen = request.IsContentSeen,
            Search = request.Search,
            SearchLanguageCode = request.SearchLanguageCode,
            CreatedAfter = request.CreatedAfter,
            CreatedBefore = request.CreatedBefore,
            DueAfter = request.DueAfter,
            DueBefore = request.DueBefore,
            ExcludeApiOnly = request.ExcludeApiOnly,
            Process = request.Process,
            SystemLabel = request.SystemLabel,
            UpdatedAfter = request.UpdatedAfter,
            UpdatedBefore = request.UpdatedBefore,
            ExternalReference = request.ExternalReference,
            ExtendedStatus = request.ExtendedStatus,
            Org = request.Org,
            Party = request.Party?.Select(x => x.ToLowerInvariant()).ToList(),
            ServiceResource = request.ServiceResource,
            Status = request.Status,
        };
    }
}
