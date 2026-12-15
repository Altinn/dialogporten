using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.AccessManagement.Queries.GetParties;
using Digdir.Domain.Dialogporten.WebApi.Common;
using Digdir.Domain.Dialogporten.WebApi.Common.Authorization;
using Digdir.Domain.Dialogporten.WebApi.Common.Swagger;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.PreProcessors;
using FastEndpoints;
using Mediator;

namespace Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.EndUser.AccessManagement.Queries.GetParties;

[OpenApiOperationId("GetParties")]
[OpenApiExtras(
    scopes: [AuthorizationScope.EndUser],
    securitySchemes: [OpenApiSecurityScheme.IdportenSecurityScheme, OpenApiSecurityScheme.MaskinportenSecurityScheme])
]
public sealed class GetPartiesEndpoint : EndpointWithoutRequest<PartiesDto>
{
    private readonly ISender _sender;

    public GetPartiesEndpoint(ISender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);

        _sender = sender;
    }

    public override void Configure()
    {
        Get("parties");
        PreProcessor<RequireJsonAcceptPreProcessor>();
        Policies(AuthorizationPolicy.EndUser);
        Group<EndUserGroup>();

        Description(d => d
            .Produces<PartiesDto>()
            .ProducesDpProblemFor(
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden
            ));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var result = await _sender.Send(new GetPartiesQuery(), ct);
        await Send.OkAsync(result, ct);
    }
}
