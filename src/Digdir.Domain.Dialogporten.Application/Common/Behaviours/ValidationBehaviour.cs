using Digdir.Domain.Dialogporten.Application.Common.Behaviours.DataLoader;
using Digdir.Domain.Dialogporten.Application.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using FluentValidation;
using Mediator;

namespace Digdir.Domain.Dialogporten.Application.Common.Behaviours;

internal sealed class ValidationBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;
    private readonly IDataLoaderContext _dataLoaderContext;

    public ValidationBehaviour(IEnumerable<IValidator<TRequest>> validators, IDataLoaderContext dataLoaderContext)
    {
        ArgumentNullException.ThrowIfNull(validators);
        ArgumentNullException.ThrowIfNull(dataLoaderContext);

        _validators = validators;
        _dataLoaderContext = dataLoaderContext;
    }

    public async ValueTask<TResponse> Handle(TRequest message, MessageHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
    {
        if (!_validators.Any())
        {
            return await next(message, cancellationToken);
        }

        var context = new ValidationContext<TRequest>(message);
        foreach (var (key, value) in _dataLoaderContext)
        {
            context.RootContextData.Add(key, value);
        }

        var validationResults = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));
        var failures = validationResults
            .SelectMany(x => x.Errors)
            .Where(x => x is not null)
            .ToList();

        if (failures.Count == 0)
        {
            return await next(message, cancellationToken);
        }

        if (OneOfExtensions.TryConvertToOneOf<TResponse>(new ValidationError(failures), out var result))
        {
            return result;
        }

        throw new ValidationException(failures);
    }
}
