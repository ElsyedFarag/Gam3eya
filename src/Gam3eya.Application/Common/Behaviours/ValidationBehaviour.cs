using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using MediatR;

namespace Gam3eya.Application.Common.Behaviours;

public class ValidationBehaviour<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehaviour(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!_validators.Any())
        {
            return await next(cancellationToken);
        }

        var context = new ValidationContext<TRequest>(request);

        var validationResults = await Task.WhenAll(
            _validators.Select(v =>
                v.ValidateAsync(context, cancellationToken)));

        var failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count > 0)
        {
            // Throw the application-level exception (not FluentValidation's own
            // ValidationException) so that ExceptionHandlingMiddleware, which only
            // recognizes Gam3eya.Application.Common.Exceptions.ValidationException,
            // can translate it into a proper 400 Bad Request response.
            throw new Gam3eya.Application.Common.Exceptions.ValidationException(failures);
        }

        return await next(cancellationToken);
    }
}
