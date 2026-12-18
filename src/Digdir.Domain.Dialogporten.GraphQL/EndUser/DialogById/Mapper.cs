#pragma warning disable CS0618 // Obsolete legacy authorization fields are mapped for backwards compatibility
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.Common;

namespace Digdir.Domain.Dialogporten.GraphQL.EndUser.DialogById;

internal static class DialogByIdMapExtensions
{
    public static Dialog ToDialog(this DialogDto source) => new()
    {
        Id = source.Id,
        Revision = source.Revision,
        Org = source.Org,
        ServiceResource = source.ServiceResource,
        ServiceResourceType = source.ServiceResourceType,
        Party = source.Party,
        Progress = source.Progress,
        Process = source.Process,
        PrecedingProcess = source.PrecedingProcess,
        ExtendedStatus = source.ExtendedStatus,
        ExternalReference = source.ExternalReference,
        DueAt = source.DueAt,
        ExpiresAt = source.ExpiresAt,
        CreatedAt = source.CreatedAt,
        UpdatedAt = source.UpdatedAt,
        ContentUpdatedAt = source.ContentUpdatedAt,
        DialogToken = source.DialogToken,
        Status = source.Status.ToGraphQl(),
        HasUnopenedContent = source.HasUnopenedContent,
        FromServiceOwnerTransmissionsCount = source.FromServiceOwnerTransmissionsCount,
        FromPartyTransmissionsCount = source.FromPartyTransmissionsCount,
        HasMoreTransmissions = source.HasMoreTransmissions,
        IsApiOnly = source.IsApiOnly,
        Content = source.Content?.ToContent(),
        Attachments = source.Attachments.Select(ToAttachment).ToList(),
        ExcludedAttachments = source.ExcludedAttachments?.Select(ToExcludedElement).ToList() ?? [],
        GuiActions = source.GuiActions.Select(ToGuiAction).ToList(),
        ExcludedGuiActions = source.ExcludedGuiActions?.Select(ToExcludedElement).ToList() ?? [],
        ApiActions = source.ApiActions.Select(ToApiAction).ToList(),
        ExcludedApiActions = source.ExcludedApiActions?.Select(ToExcludedElement).ToList() ?? [],
        Activities = source.Activities.Select(ToActivity).ToList(),
        SeenSinceLastUpdate = source.SeenSinceLastUpdate.Select(ToSeenLog).ToList(),
        SeenSinceLastContentUpdate = source.SeenSinceLastContentUpdate.Select(ToSeenLog).ToList(),
        IsContentSeen = source.IsContentSeen,
        Transmissions = source.Transmissions.Select(ToTransmission).ToList(),
        ExcludedTransmissions = source.ExcludedTransmissions?.Select(ToExcludedElement).ToList() ?? [],
        EndUserContext = source.EndUserContext.ToEndUserContext()
    };

    internal static Content ToContent(this ContentDto source) => new()
    {
        Title = source.Title.ToGraphQlContentValue(),
        Summary = source.Summary.ToGraphQlContentValueOrNull(),
        SenderName = source.SenderName.ToGraphQlContentValueOrNull(),
        AdditionalInfo = source.AdditionalInfo.ToGraphQlContentValueOrNull(),
        ExtendedStatus = source.ExtendedStatus.ToGraphQlContentValueOrNull(),
        MainContentReference = source.MainContentReference.ToGraphQlContentValueOrNull()
    };

    internal static EndUserContext ToEndUserContext(this DialogEndUserContextDto source) => new()
    {
        Revision = source.Revision,
        SystemLabels = source.SystemLabels.Select(x => x.ToGraphQl()).ToList()
    };

    internal static ExcludedElement ToExcludedElement(this ExcludedElementDto source) => new()
    {
        Id = source.Id,
        CreatedAt = source.CreatedAt
    };

    internal static Attachment ToAttachment(this DialogAttachmentDto source) => new()
    {
        Id = source.Id,
        DisplayName = source.DisplayName.ToGraphQlLocalizations(),
        Name = source.Name,
        Urls = source.Urls.Select(ToAttachmentUrl).ToList(),
        ExpiresAt = source.ExpiresAt,
        IsAuthorized = source.IsAuthorized
    };

    internal static AttachmentUrl ToAttachmentUrl(this DialogAttachmentUrlDto source) => new()
    {
        Id = source.Id,
        Url = source.Url,
        MediaType = source.MediaType,
        ConsumerType = source.ConsumerType.ToGraphQl()
    };

    internal static Attachment ToAttachment(this DialogTransmissionAttachmentDto source) => new()
    {
        Id = source.Id,
        DisplayName = source.DisplayName.ToGraphQlLocalizations(),
        Name = source.Name,
        Urls = source.Urls.Select(ToAttachmentUrl).ToList(),
        ExpiresAt = source.ExpiresAt,
        IsAuthorized = source.IsAuthorized
    };

    internal static AttachmentUrl ToAttachmentUrl(this DialogTransmissionAttachmentUrlDto source) => new()
    {
        Id = source.Id,
        Url = source.Url,
        MediaType = source.MediaType,
        ConsumerType = source.ConsumerType.ToGraphQl()
    };

    internal static GuiAction ToGuiAction(this DialogGuiActionDto source) => new()
    {
        Id = source.Id,
        Action = source.Action,
        Url = source.Url,
        AuthorizationAttribute = source.AuthorizationAttribute,
        IsAuthorized = source.IsAuthorized,
        IsDeleteDialogAction = source.IsDeleteDialogAction,
        Priority = source.Priority.ToGraphQl(),
        HttpMethod = source.HttpMethod.ToGraphQl(),
        Title = source.Title.ToGraphQlLocalizations(),
        Prompt = (source.Prompt ?? []).ToGraphQlLocalizations()
    };

    internal static ApiAction ToApiAction(this DialogApiActionDto source) => new()
    {
        Id = source.Id,
        Action = source.Action,
        AuthorizationAttribute = source.AuthorizationAttribute,
        IsAuthorized = source.IsAuthorized,
        Name = source.Name,
        Endpoints = source.Endpoints.Select(ToApiActionEndpoint).ToList()
    };

    internal static ApiActionEndpoint ToApiActionEndpoint(this DialogApiActionEndpointDto source) => new()
    {
        Id = source.Id,
        Version = source.Version,
        Url = source.Url,
        HttpMethod = source.HttpMethod.ToGraphQl(),
        DocumentationUrl = source.DocumentationUrl,
        RequestSchema = source.RequestSchema,
        ResponseSchema = source.ResponseSchema,
        Deprecated = source.Deprecated,
        SunsetAt = source.SunsetAt
    };

    internal static SeenLog ToSeenLog(this DialogSeenLogDto source) => new()
    {
        Id = source.Id,
        SeenAt = source.SeenAt,
        SeenBy = source.SeenBy.ToGraphQlActor(),
        IsViaServiceOwner = source.IsViaServiceOwner,
        IsCurrentEndUser = source.IsCurrentEndUser
    };

    internal static Activity ToActivity(this DialogActivityDto source) => new()
    {
        Id = source.Id,
        CreatedAt = source.CreatedAt,
        ExtendedType = source.ExtendedType,
        Type = source.Type.ToGraphQl(),
        TransmissionId = source.TransmissionId,
        PerformedBy = source.PerformedBy.ToGraphQlActor(),
        Description = source.Description.ToGraphQlLocalizations()
    };

    internal static Transmission ToTransmission(this DialogTransmissionDto source) => new()
    {
        Id = source.Id,
        CreatedAt = source.CreatedAt,
        AuthorizationAttribute = source.AuthorizationAttribute,
        IsAuthorized = source.IsAuthorized,
        ExtendedType = source.ExtendedType,
        ExternalReference = source.ExternalReference,
        RelatedTransmissionId = source.RelatedTransmissionId,
        Type = source.Type.ToGraphQl(),
        Sender = source.Sender.ToGraphQlActor(),
        IsOpened = source.IsOpened,
        Content = source.Content?.ToTransmissionContent(),
        Attachments = source.Attachments.Select(ToAttachment).ToList(),
        ExcludedAttachments = source.ExcludedAttachments?.Select(ToExcludedElement).ToList() ?? [],
        NavigationalActions = source.NavigationalActions.Select(ToNavigationalAction).ToList(),
        ExcludedNavigationalActions = source.ExcludedNavigationalActions?.Select(ToExcludedElement).ToList() ?? []
    };

    internal static TransmissionContent ToTransmissionContent(this DialogTransmissionContentDto source) => new()
    {
        Title = source.Title.ToGraphQlContentValue(),
        Summary = source.Summary.ToGraphQlContentValueOrNull(),
        ContentReference = source.ContentReference.ToGraphQlContentValueOrNull()
    };

    internal static TransmissionNavigationalAction ToNavigationalAction(this DialogTransmissionNavigationalActionDto source) => new()
    {
        Id = source.Id,
        Title = source.Title.ToGraphQlLocalizations(),
        Url = source.Url,
        ExpiresAt = source.ExpiresAt,
        IsAuthorized = source.IsAuthorized
    };
}
