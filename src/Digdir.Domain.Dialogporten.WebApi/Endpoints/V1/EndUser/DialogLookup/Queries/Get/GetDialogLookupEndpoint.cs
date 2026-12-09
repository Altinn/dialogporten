using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.DialogLookup.Queries.Get;
using Digdir.Domain.Dialogporten.WebApi.Common;
using Digdir.Domain.Dialogporten.WebApi.Common.Authorization;
using Digdir.Domain.Dialogporten.WebApi.Common.Extensions;
using Digdir.Domain.Dialogporten.WebApi.Common.Swagger;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Extensions;
using FastEndpoints;
using Mediator;
using Constants = Digdir.Domain.Dialogporten.WebApi.Common.Constants;
using GetDialogLookupQuery = Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.DialogLookup.Queries.Get.GetDialogLookupQuery;

namespace Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.EndUser.DialogLookup.Queries.Get;

[OpenApiOperationId("GetDialogLookup")]
[OpenApiExtras(
    scopes: [AuthorizationScope.EndUser],
    securitySchemes: [OpenApiSecurityScheme.IdportenSecurityScheme, OpenApiSecurityScheme.MaskinportenSecurityScheme])
]
public sealed class GetDialogLookupEndpoint : Endpoint<GetDialogLookupRequest, EndUserIdentifierLookupDto>
{
    private readonly ISender _sender;

    public GetDialogLookupEndpoint(ISender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);
        _sender = sender;
    }

    public override void Configure()
    {
        Get("dialoglookup");
        Policies(AuthorizationPolicy.EndUser);
        Group<EndUserGroup>();

        Description(b => b
            .Produces<EndUserIdentifierLookupDto>()
            .ProducesDpProblemFor(
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound
            )
        );
    }

    public override async Task HandleAsync(GetDialogLookupRequest req, CancellationToken ct)
    {
        var query = new GetDialogLookupQuery
        {
            InstanceRef = req.InstanceRef,
            AcceptedLanguages = req.AcceptedLanguages?.AcceptedLanguage
        };

        var result = await _sender.Send(query, ct);

        await result.Match(
            dto => Send.OkAsync(dto, ct),
            notFound => this.NotFoundAsync(notFound, ct),
            forbidden => this.ForbiddenAsync(forbidden, ct),
            validationError => this.BadRequestAsync(validationError, ct));
    }
}

[OpenApiTypeName(nameof(GetDialogLookupRequest))]
public sealed class GetDialogLookupRequest
{
    [QueryParam]
    public string InstanceRef { get; set; } = null!;

    [FromHeader(Constants.AcceptLanguage, isRequired: false)]
    public AcceptedLanguages? AcceptedLanguages { get; set; } = null;
}
