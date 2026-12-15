using System.Diagnostics.CodeAnalysis;
using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.WebApi.Common;
using Digdir.Domain.Dialogporten.WebApi.Common.Authorization;
using Digdir.Domain.Dialogporten.WebApi.Common.Extensions;
using Digdir.Domain.Dialogporten.WebApi.Common.Swagger;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Extensions;
using FastEndpoints;
using Mediator;
using Constants = Digdir.Domain.Dialogporten.WebApi.Common.Constants;

namespace Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.EndUser.Dialogs.Queries.Get;

[OpenApiOperationId("GetDialog")]
[OpenApiExtras(
    scopes: [AuthorizationScope.EndUser],
    securitySchemes: [OpenApiSecurityScheme.IdportenSecurityScheme, OpenApiSecurityScheme.MaskinportenSecurityScheme])
]
public sealed class GetDialogEndpoint : Endpoint<GetDialogRequest, DialogDto>
{
    private readonly ISender _sender;

    public GetDialogEndpoint(ISender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);

        _sender = sender;
    }

    public override void Configure()
    {
        Get("dialogs/{dialogId}");
        Policies(AuthorizationPolicy.EndUser);
        Group<EndUserGroup>();

        Description(d => d
            .Produces<DialogDto>()
            .ProducesDpProblemFor(
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status410Gone
            )
        );
    }

    // IDE0072 does not yet recognize union types as exhaustive
    [SuppressMessage("Style", "IDE0072:Add missing cases")]
    public override async Task HandleAsync(GetDialogRequest req, CancellationToken ct)
    {
        var query = new GetDialogQuery
        {
            DialogId = req.DialogId,
            AcceptedLanguages = req.AcceptedLanguages?.AcceptedLanguage
        };

        var result = await _sender.Send(query, ct);
        await (result switch
        {
            DialogDto dto => OkWithETagAsync(dto),
            EntityNotFound notFound => this.NotFoundAsync(notFound, ct),
            EntityNotVisible notVisible => this.NotVisibleAsync(notVisible, ct),
            EntityExpired expired => this.ExpiredAsync(expired, ct),
            EntityDeleted deleted => this.GoneAsync(deleted, ct),
            Forbidden forbidden => this.ForbiddenAsync(forbidden, ct),
            _ => throw new ArgumentOutOfRangeException()
        });

        Task OkWithETagAsync(DialogDto dto)
        {
            HttpContext.Response.Headers.ETag = dto.Revision.ToString();
            return Send.OkAsync(dto, ct);
        }
    }
}

[OpenApiTypeName(nameof(GetDialogRequest))]
public sealed class GetDialogRequest
{
    public Guid DialogId { get; set; }

    [FromHeader(Constants.AcceptLanguage, isRequired: false)]
    public AcceptedLanguages? AcceptedLanguages { get; set; } = null;
}
