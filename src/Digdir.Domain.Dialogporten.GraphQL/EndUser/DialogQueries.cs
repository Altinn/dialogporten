using System.Diagnostics.CodeAnalysis;
using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Common.Pagination.Continuation;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Search;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.DialogById;
using Digdir.Domain.Dialogporten.GraphQL.EndUser.SearchDialogs;
using FluentValidation;
using Mediator;
using static Digdir.Domain.Dialogporten.GraphQL.Common.Constants;
using GetDialogDto = Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Get.DialogDto;

namespace Digdir.Domain.Dialogporten.GraphQL.EndUser;

public partial class Queries
{
    // IDE0072 does not yet recognize union types as exhaustive
    [SuppressMessage("Style", "IDE0072:Add missing cases")]
    public async Task<DialogByIdPayload> GetDialogById(
        [Service] ISender mediator,
        [Service] IHttpContextAccessor httpContextAccessor,
        [Argument] Guid dialogId,
        [GlobalState(AcceptLanguage)] AcceptedLanguages? acceptLanguage,
        CancellationToken cancellationToken)
    {
        var request = new GetDialogQuery
        {
            DialogId = dialogId,
            AcceptedLanguages = acceptLanguage?.AcceptedLanguage
        };

        var result = await mediator.Send(request, cancellationToken);
        return result switch
        {
            GetDialogDto dialog => new DialogByIdPayload { Dialog = dialog.ToDialog() },
            EntityNotFound notFound => new DialogByIdPayload { Errors = [new DialogByIdNotFound { Message = notFound.Message }] },
            EntityNotVisible notVisible => NotVisible(notVisible),
            EntityExpired expired => new DialogByIdPayload
            {
                Errors =
                [
                    new DialogByIdExpired
                    {
                        Message = expired.Message,
                        ExpiredAt = expired.ExpiredAt
                    }
                ]
            },
            EntityDeleted deleted => new DialogByIdPayload { Errors = [new DialogByIdDeleted { Message = deleted.Message }] },
            Forbidden forbidden => ForbiddenPayload(forbidden),
            _ => throw new ArgumentOutOfRangeException()
        };

        DialogByIdPayload NotVisible(EntityNotVisible notVisible)
        {
            httpContextAccessor.HttpContext?.Response.Headers.Expires = notVisible.VisibleFrom.ToString("R");

            return new DialogByIdPayload
            {
                Errors =
                [
                    new DialogByIdNotVisible()
                    {
                        Message = notVisible.Message,
                        VisibleFrom = notVisible.VisibleFrom
                    }
                ]
            };
        }

        static DialogByIdPayload ForbiddenPayload(Forbidden forbidden)
        {
            var response = new DialogByIdPayload();

            if (forbidden.Reasons.Any(x => x.Contains(Constants.AltinnAuthLevelTooLow)))
            {
                response.Errors.Add(new DialogByIdForbiddenAuthLevelTooLow());
            }
            else
            {
                response.Errors.Add(new DialogByIdForbidden());
            }

            return response;
        }
    }

    public async Task<SearchDialogsPayload> SearchDialogs(
        [Service] ISender mediator,
        [Service] IValidator<SearchDialogInput> inputValidator,
        [GlobalState(AcceptLanguage)] AcceptedLanguages? acceptLanguage,
        SearchDialogInput input,
        CancellationToken cancellationToken)
    {
        var validationResult = await inputValidator.ValidateAsync(input, cancellationToken);
        if (!validationResult.IsValid)
        {
            return new SearchDialogsPayload
            {
                Errors =
                [
                    .. validationResult.Errors.Select(x => new SearchDialogValidationError
                    {
                        Message = x.ErrorMessage
                    })
                ]
            };
        }

        var searchDialogQuery = input.ToSearchDialogQuery();
        searchDialogQuery.AcceptedLanguages = acceptLanguage?.AcceptedLanguage;

        if (!ContinuationTokenSet<SearchDialogQueryOrderDefinition, DialogEntity>.TryParse(
            input.ContinuationToken, out var continuationTokenSet) && input.ContinuationToken != null)
        {
            return new SearchDialogsPayload
            {
                Errors = [new SearchDialogContinuationTokenParsingError()]
            };
        }

        searchDialogQuery.ContinuationToken = continuationTokenSet;

        if (!input.OrderBy.TryToOrderSet(out var orderSet) && input.OrderBy != null)
        {
            return new SearchDialogsPayload
            {
                Errors = [new SearchDialogOrderByParsingError()]
            };
        }

        searchDialogQuery.OrderBy = orderSet;

        var result = await mediator.Send(searchDialogQuery, cancellationToken);

        return result.Match(
            paginatedList => paginatedList.ToSearchDialogsPayload(),
            validationError => new SearchDialogsPayload
            {
                Errors = [.. validationError.Errors.Select(x => new SearchDialogValidationError { Message = x.ErrorMessage })]
            },
            forbidden => new SearchDialogsPayload { Errors = [new SearchDialogForbidden()] },
            domainError => new SearchDialogsPayload
            {
                Errors = [.. domainError.Errors.Select(x => new SearchDialogDomainError { Message = x.ErrorMessage })]
            });
    }
}
