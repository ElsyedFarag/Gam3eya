using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Contracts.Responses;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Gam3eya.API.Middleware;

public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(
        HttpContext context,
        Exception exception)
    {
        var isExpected = exception is ForbiddenException
            or NotFoundException
            or ConflictException
            or ValidationException
            or UnauthorizedAccessException
            or DbUpdateConcurrencyException;

        if (isExpected)
        {
            logger.LogWarning(
                exception,
                "Handled exception on {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }
        else
        {
            logger.LogError(
                exception,
                "Unhandled exception on {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }

        (
            HttpStatusCode statusCode,
            string message,
            IReadOnlyCollection<string>? errors
        ) result = exception switch
        {
            UnauthorizedAccessException =>
                (
                    HttpStatusCode.Unauthorized,
                    "Unauthorized access.",
                    null
                ),

            ForbiddenException =>
                (
                    HttpStatusCode.Forbidden,
                    exception.Message,
                    null
                ),

            NotFoundException =>
                (
                    HttpStatusCode.NotFound,
                    exception.Message,
                    null
                ),

            ConflictException =>
                (
                    HttpStatusCode.Conflict,
                    exception.Message,
                    null
                ),

            // A RowVersion mismatch means someone else changed (or is
            // simultaneously changing) the same financial record between
            // our read and our save - e.g. two concurrent payments against
            // the same Installment. Surfacing this as 409 tells the client
            // to reload the record and retry rather than silently
            // overwriting the other change.
            DbUpdateConcurrencyException =>
                (
                    HttpStatusCode.Conflict,
                    "تم تعديل هذا السجل من مستخدم آخر في نفس اللحظة. يرجى إعادة تحميل البيانات والمحاولة مرة أخرى.",
                    null
                ),

            ValidationException validationException =>
                (
                    HttpStatusCode.BadRequest,
                    validationException.Message,
                    validationException.Errors
                        .SelectMany(x => x.Value)
                        .ToList()
                ),

            InvalidOperationException =>
                (
                    HttpStatusCode.BadRequest,
                    exception.Message,
                    null
                ),

            ArgumentException =>
                (
                    HttpStatusCode.BadRequest,
                    exception.Message,
                    null
                ),

            NotImplementedException =>
                (
                    HttpStatusCode.NotImplemented,
                    "Feature not yet implemented.",
                    null
                ),

            _ =>
                (
                    HttpStatusCode.InternalServerError,
                    "An unexpected error occurred. Please try again later.",
                    null
                )
        };

        var response = ApiResponse.Fail(
            message: result.message,
            errors: result.errors,
            statusCode: (int)result.statusCode,
            traceId: context.TraceIdentifier);

        context.Response.StatusCode = (int)result.statusCode;

        await context.Response.WriteAsJsonAsync(response);
    }
}
