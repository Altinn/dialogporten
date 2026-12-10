using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Update;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.WebApi.Common;
using Digdir.Domain.Dialogporten.WebApi.Common.Swagger;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Problem.Builder;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Problem.Factory;
using Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Problem.Types;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.AspNetCore.Mvc;
using NSwag.Annotations;
using Constants = Digdir.Domain.Dialogporten.WebApi.Common.Constants;
using DialogportenAuthorizationPolicy = Digdir.Domain.Dialogporten.WebApi.Common.Authorization.AuthorizationPolicy;
using ProblemDetails = Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.Common.Problem.Types.ProblemDetails;

namespace Digdir.Domain.Dialogporten.WebApi.Endpoints.V1.ServiceOwner.Dialogs.Commands.Patch;

/* Since minimal apis don't support JSON patch documents out of the box,
 * and we've not been able to find a good alternative library for it yet,
 * we've decided to use the old way of doing it using controllers and
 * NewtonsoftJson. System.Text.Json will still be used for everything
 * else. */

[ApiController]
[Route("api/v1/serviceowner/dialogs")]
[Tags(ServiceOwnerGroup.RoutePrefix)]
[Authorize(Policy = DialogportenAuthorizationPolicy.ServiceProvider)]
public sealed class PatchDialogsController : ControllerBase
{
    private readonly ISender _sender;

    public PatchDialogsController(ISender sender)
    {
        ArgumentNullException.ThrowIfNull(sender);

        _sender = sender;
    }

    /// <summary>
    /// Patch a single dialog
    /// </summary>
    /// <remarks>
    /// Patches a dialog aggregate with a RFC6902 JSON Patch document. The patch document must be a JSON array of RFC6902 operations.
    /// See [https://tools.ietf.org/html/rfc6902](https://tools.ietf.org/html/rfc6902) for more information.
    ///
    /// A transmission can only be opened once, so only the first 'TransmissionOpened' activity per transmission is stored. Any 'TransmissionOpened' activity referencing a transmission that already has one, either on the dialog or earlier in the same request, is silently skipped regardless of who performed it. Skipped activities are still validated, and their ids are not stored. Other changes in the request are applied as normal.
    ///
    /// Optimistic concurrency control is implemented using the If-Match header. Supply the Revision value from the GetDialog endpoint to ensure that the dialog is not modified/deleted by another request in the meantime.
    /// </remarks>
    /// <response code="204">Patch was successfully applied.</response>
    /// <response code="400">Validation error occurred. See problem details for a list of errors.</response>
    /// <response code="401">Missing or invalid authentication token. Requires a Maskinporten-token with the scope \"digdir:dialogporten.serviceprovider\"</response>
    /// <response code="403">Unauthorized to update a dialog for the given serviceResource (not owned by authenticated organization or has additional scope requirements defined in policy)</response>
    /// <response code="404">The given dialog ID was not found or is deleted</response>
    /// <response code="410">The dialog with the given key is removed</response>
    /// <response code="412">The supplied Revision does not match the current Revision of the dialog</response>
    /// <response code="422">Domain error occurred. See problem details for a list of errors.</response>
    [HttpPatch("{dialogId}")]
    [Consumes("application/json", "application/json-patch+json")]
    [OpenApiOperationId("PatchDialog")]
    [OpenApiOperation("V1ServiceOwnerDialogsPatchDialog")]
    [OpenApiExtras(
        scopes: [AuthorizationScope.ServiceProvider],
        securitySchemes: [OpenApiSecurityScheme.MaskinportenSecurityScheme])
    ]
    [ProducesResponseType(typeof(void), StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(void), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseHeader(StatusCodes.Status204NoContent, Constants.ETag, "The new UUID ETag of the dialog", "123e4567-e89b-12d3-a456-426614174000")]
    public async Task<IActionResult> Patch(
        [FromRoute] Guid dialogId,
        [FromHeader(Name = Constants.IfMatch)] Guid? etag,
        [FromBody] JsonPatchDocument<UpdateDialogDto> patchDocument,
        [OpenApiIgnore][FromQuery] bool? isSilentUpdate,
        CancellationToken ct)
    {
        var dialogQueryResult = await _sender.Send(new GetDialogQuery { DialogId = dialogId }, ct);
        if (!dialogQueryResult.TryPickT0(out var dialog, out var errors))
        {
            return errors.Match<IActionResult>(
                notFound => NotFound(
                    ProblemDetailsBuilderFactory
                        .NotFound()
                        .WithErrors(notFound.ToValidationResults())
                        .ForContext(HttpContext)
                        .Build()
                ),
                validationFailed => BadRequest(
                    ProblemDetailsBuilderFactory
                        .BadRequest()
                        .WithErrors(validationFailed.Errors.ToList())
                        .ForContext(HttpContext)
                        .Build()
                )
            );
        }

        var updateDialogDto = dialog.ToUpdateDialogDto();
        patchDocument.ApplyTo(updateDialogDto, ModelState);
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        InitializeListProperties(updateDialogDto);

        var command = new UpdateDialogCommand
        {
            Id = dialogId,
            IfMatchDialogRevision = etag,
            Dto = updateDialogDto,
            IsSilentUpdate = isSilentUpdate ?? false,
        };

        var result = await _sender.Send(command, ct);
        return result.Match(
            success =>
            {
                HttpContext.Response.Headers.Append(Constants.ETag, success.Revision.ToString());
                return (IActionResult)NoContent();
            },
            notFound => NotFound(
                ProblemDetailsBuilderFactory
                    .NotFound()
                    .WithErrors(notFound.ToValidationResults())
                    .ForContext(HttpContext)
                    .Build()
            ),
            entityDeleted => StatusCode(
                StatusCodes.Status410Gone,
                ProblemDetailsBuilderFactory
                    .Gone()
                    .WithErrors(entityDeleted.ToValidationResults())
                    .ForContext(HttpContext)
                    .Build()
            ),
            validationFailed => BadRequest(
                ProblemDetailsBuilderFactory.BadRequest()
                    .WithErrors(validationFailed.Errors.ToList())
                    .ForContext(HttpContext)
                    .Build()
            ),
            forbidden => new ObjectResult(ProblemDetailsBuilderFactory
                .Forbidden()
                .WithErrors(forbidden.ToValidationResults())
                .ForContext(HttpContext)
                .Build()
            ),
            domainError => UnprocessableEntity(
                ProblemDetailsBuilderFactory
                    .UnprocessableEntity()
                    .WithErrors(domainError.ToValidationResults())
                    .ForContext(HttpContext)
                    .Build()
            ),
            concurrencyError => new ObjectResult(
                ProblemDetailsBuilderFactory
                    .PreconditionFailed()
                    .ForContext(HttpContext)
                    .Build()
            )
            {
                StatusCode = StatusCodes.Status412PreconditionFailed
            },
            conflict => new ObjectResult(
                ProblemDetailsBuilderFactory
                    .Conflict()
                    .WithErrors(conflict.ToValidationResults())
                    .ForContext(HttpContext)
                    .Build()
            )
            {
                StatusCode = StatusCodes.Status409Conflict
            }
        );
    }

    private static void InitializeListProperties(UpdateDialogDto dto)
    {
        dto.SearchTags ??= [];
        dto.Attachments ??= [];
        dto.Transmissions ??= [];
        dto.GuiActions ??= [];
        dto.ApiActions ??= [];
        dto.Activities ??= [];
    }
}
