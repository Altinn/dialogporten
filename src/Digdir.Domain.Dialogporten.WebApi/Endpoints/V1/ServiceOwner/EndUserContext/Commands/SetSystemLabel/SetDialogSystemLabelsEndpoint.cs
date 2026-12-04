using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Common.Actors;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.EndUserContext.Commands.SetSystemLabels;
using Digdir.Domain.Dialogporten.Domain.DialogEndUserContexts.Entities;
using Digdir.Domain.Dialogporten.WebApi.Common;
using Digdir.Domain.Dialogporten.WebApi.Common.Authorization;
using Digdir.Domain.Dialogporten.WebApi.Common.Extensions;
using Digdir.Domain.Dialogporten.WebApi.Common.Swagger;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Extensions;
using FastEndpoints;
using Mediator;
using Constants = Digdir.Domain.Dialogporten.WebApi.Common.Constants;

namespace Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.ServiceOwner.EndUserContext.Commands.SetSystemLabel;

[OpenApiOperationId("SetDialogSystemLabels")]
[OpenApiExtras(
    scopes: [AuthorizationScope.ServiceProvider],
    securitySchemes: [OpenApiSecurityScheme.MaskinportenSecurityScheme])
]
public sealed class SetDialogSystemLabelsEndpoint : Endpoint<SetDialogSystemLabelRequest>
{
    private readonly ISender _sender;

    public SetDialogSystemLabelsEndpoint(ISender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);

        _sender = sender;
    }

    public override void Configure()
    {
        Put("dialogs/{dialogId}/endusercontext/systemlabels");
        Policies(AuthorizationPolicy.ServiceProvider);
        Group<ServiceOwnerGroup>();

        Description(b => b
            .Produces(StatusCodes.Status204NoContent)
            .ProducesDpProblemFor(
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict,
                StatusCodes.Status410Gone,
                StatusCodes.Status412PreconditionFailed,
                StatusCodes.Status422UnprocessableEntity
            ));
    }

    public override async Task HandleAsync(SetDialogSystemLabelRequest req, CancellationToken ct)
    {
        var command = new SetSystemLabelCommand
        {
            DialogId = req.DialogId,
            EndUserId = req.EnduserId,
            PerformedBy = req.PerformedBy,
            AddLabels = req.AddLabels,
            RemoveLabels = req.RemoveLabels,
            IfMatchEndUserContextRevision = req.IfMatchEnduserContextRevision
        };

        var result = await _sender.Send(command, ct);
        await result.Match(
            success =>
            {
                HttpContext.Response.Headers.Append(Constants.ETag, success.Revision.ToString());
                return Send.NoContentAsync(ct);
            },
            notFound => this.NotFoundAsync(notFound, ct),
            deleted => this.GoneAsync(deleted, ct),
            forbidden => this.ForbiddenAsync(forbidden, ct),
            domainError => this.UnprocessableEntityAsync(domainError, ct),
            validationError => this.BadRequestAsync(validationError, ct),
            concurrencyError => this.PreconditionFailed(ct),
            conflict => this.ConflictAsync(conflict, ct));
    }
}

[OpenApiTypeName(nameof(SetDialogSystemLabelRequest))]
public sealed class SetDialogSystemLabelRequest
{
    private readonly List<SystemLabel.Values> _addLabels = [];

    [FromHeader(headerName: Constants.IfMatch, isRequired: false, removeFromSchema: true)]
    public Guid? IfMatchEnduserContextRevision { get; set; }

    [QueryParam]
    public string? EnduserId { get; init; }

    public Guid DialogId { get; set; }

    /// <summary>
    /// List of system labels to set on target dialogs
    /// </summary>
    [Obsolete("Use AddLabels instead. This property will be removed in a future version.")]
    public IReadOnlyCollection<SystemLabel.Values> SystemLabels
    {
        get => _addLabels;
        init => _addLabels.AddRange(value);
    }

    /// <summary>
    /// List of system labels to add to target dialogs. If multiple instances of 'bin', 'archive', or 'default' are provided, the last one will be used.
    /// </summary>
    public IReadOnlyCollection<SystemLabel.Values> AddLabels
    {
        get => _addLabels;
        init => _addLabels.AddRange(value);
    }

    /// <summary>
    /// List of system labels to remove from target dialogs. If 'bin' or 'archive' is removed, the 'default' label will be added automatically unless 'bin' or 'archive' is also in the AddLabels list.
    /// </summary>
    public IReadOnlyCollection<SystemLabel.Values> RemoveLabels { get; init; } = [];

    /// <summary>
    /// Optional actor metadata describing who performed the change. Only available for admin-integrations when EnduserId is omitted.
    /// </summary>
    public ActorDto? PerformedBy { get; init; }
}
