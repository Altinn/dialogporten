using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.ServiceOwnerContext.Commands.Update;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.ServiceOwnerContext.Queries.GetServiceOwnerLabels;
using Digdir.Domain.Dialogporten.WebApi.Common;
using Digdir.Domain.Dialogporten.WebApi.Common.Authorization;
using Digdir.Domain.Dialogporten.WebApi.Common.Extensions;
using Digdir.Domain.Dialogporten.WebApi.Common.Swagger;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Extensions;
using FastEndpoints;
using Mediator;
using Constants = Digdir.Domain.Dialogporten.WebApi.Common.Constants;
using ServiceOwnerLabelDto =
    Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.ServiceOwnerContext.Commands.Update.ServiceOwnerLabelDto;

namespace Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.ServiceOwner.ServiceOwnerContext.Commands.CreateServiceOwnerLabel;

[OpenApiOperationId("CreateServiceOwnerLabel")]
[OpenApiExtras(
    scopes: [AuthorizationScope.ServiceProvider, AuthorizationScope.ServiceProviderChangeTransmissions],
    securitySchemes: [OpenApiSecurityScheme.MaskinportenSecurityScheme])
]
public sealed class CreateServiceOwnerLabelEndpoint : Endpoint<CreateServiceOwnerLabelRequest>
{
    private readonly ISender _sender;

    public CreateServiceOwnerLabelEndpoint(ISender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);

        _sender = sender;
    }

    public override void Configure()
    {
        Post("dialogs/{dialogId}/context/labels");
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
                StatusCodes.Status412PreconditionFailed,
                StatusCodes.Status422UnprocessableEntity
            ));
    }

    public override async Task HandleAsync(CreateServiceOwnerLabelRequest req, CancellationToken ct)
    {
        var getServiceOwnerLabelQuery = new GetServiceOwnerLabelsQuery
        {
            DialogId = req.DialogId
        };

        var getServiceOwnerLabelResult = await _sender.Send(getServiceOwnerLabelQuery, ct);
        if (!getServiceOwnerLabelResult.TryPickT0(out var serviceOwnerLabelsResult, out var dialogNotFound))
        {
            await this.NotFoundAsync(dialogNotFound, ct);
            return;
        }

        if (req.IfMatchServiceOwnerContextRevision.HasValue &&
            req.IfMatchServiceOwnerContextRevision.Value != serviceOwnerLabelsResult.Revision)
        {
            await this.PreconditionFailed(ct);
            return;
        }

        var command = new UpdateDialogServiceOwnerContextCommand
        {
            IfMatchServiceOwnerContextRevision = req.IfMatchServiceOwnerContextRevision,
            DialogId = req.DialogId,
            Dto = new UpdateServiceOwnerContextDto
            {
                ServiceOwnerLabels =
                [
                    ..serviceOwnerLabelsResult.Labels
                        .Select(x => new ServiceOwnerLabelDto { Value = x.Value }),
                    new ServiceOwnerLabelDto { Value = req.Dto.Value }
                ]
            }
        };

        var result = await _sender.Send(command, ct);

        await result.Match(success =>
            {
                HttpContext.Response.Headers.Append(Constants.ETag, success.Revision.ToString());
                return Send.NoContentAsync(ct);
            },
            validationError => this.BadRequestAsync(validationError, ct),
            notFound => this.NotFoundAsync(notFound, ct),
            domainError => this.UnprocessableEntityAsync(domainError, ct),
            concurrencyError => this.PreconditionFailed(ct),
            conflict => this.ConflictAsync(conflict, ct));
    }
}

[OpenApiTypeName(nameof(CreateServiceOwnerLabelRequest))]
public sealed class CreateServiceOwnerLabelRequest
{
    public Guid DialogId { get; set; }

    [FromBody]
    public LabelDto Dto { get; set; } = null!;

    [FromHeader(headerName: Constants.IfMatch, isRequired: false, removeFromSchema: true)]
    public Guid? IfMatchServiceOwnerContextRevision { get; set; }
}

[OpenApiTypeName("CreateServiceOwnerLabel")]
public sealed class LabelDto
{
    public string Value { get; set; } = null!;
}
