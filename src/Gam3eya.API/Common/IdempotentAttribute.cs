using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Responses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Gam3eya.API.Common
{
    /// <summary>
    /// Makes the decorated action safe to retry: the caller must send an
    /// <c>Idempotency-Key</c> header, and a second request with the same
    /// key + same user + same endpoint + same body replays the first
    /// request's exact response instead of running the action again (e.g.
    /// recording the same Payment twice because a mobile client retried a
    /// timed-out request). Put this on any POST/PUT/PATCH action whose
    /// side effect must never happen twice - it's a no-op to add
    /// elsewhere, it just isn't needed there.
    ///
    /// Requires the action to run behind [Authorize] (reservations are
    /// scoped per authenticated user) and to bind its body to a single
    /// model via [FromBody] (that bound model is what gets hashed - see
    /// ComputeRequestHash).
    ///
    /// The actual "only one wins" guarantee comes from a unique database
    /// index on (UserId, HttpMethod, RequestPath, Key) in
    /// IdempotencyService, not from anything checked here - this filter is
    /// just the HTTP-layer wiring around it.
    /// </summary>
    public sealed class IdempotentAttribute : Attribute, IAsyncActionFilter
    {
        private const string HeaderName = "Idempotency-Key";
        private const int MaxKeyLength = 128;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var httpContext = context.HttpContext;

            if (!httpContext.Request.Headers.TryGetValue(HeaderName, out var headerValues)
                || string.IsNullOrWhiteSpace(headerValues.ToString()))
            {
                context.Result = BadRequest($"Header '{HeaderName}' is required for this request.");
                return;
            }

            var key = headerValues.ToString().Trim();
            if (key.Length > MaxKeyLength)
            {
                context.Result = BadRequest($"Header '{HeaderName}' must not exceed {MaxKeyLength} characters.");
                return;
            }

            var userId = GetUserId(httpContext.User);
            if (userId is null)
            {
                // [Authorize] should already have rejected this, but an
                // Idempotency-Key reservation is meaningless without a
                // user to scope it to - fail closed rather than silently
                // skip the whole mechanism.
                context.Result = new UnauthorizedResult();
                return;
            }

            var requestPath = httpContext.Request.Path.Value ?? string.Empty;
            var httpMethod = httpContext.Request.Method;
            var requestHash = ComputeRequestHash(context.ActionArguments);

            var idempotencyService = httpContext.RequestServices.GetRequiredService<IIdempotencyService>();

            var reservation = await idempotencyService.TryStartAsync(
                key,
                httpMethod,
                requestPath,
                userId.Value,
                requestHash,
                httpContext.RequestAborted);

            switch (reservation.Outcome)
            {
                case IdempotencyOutcome.Replayed:
                    context.Result = new ContentResult
                    {
                        Content = reservation.ResponseBody,
                        ContentType = reservation.ResponseContentType ?? "application/json",
                        StatusCode = reservation.ResponseStatusCode ?? StatusCodes.Status200OK,
                    };
                    return;

                case IdempotencyOutcome.KeyReusedWithDifferentPayload:
                    context.Result = Conflict(
                        $"Header '{HeaderName}' was already used for a different request body. Use a new key for a new request.");
                    return;

                case IdempotencyOutcome.RequestInProgress:
                    context.Result = Conflict(
                        "A request with this Idempotency-Key is already being processed. Please retry shortly.");
                    return;

                case IdempotencyOutcome.Started:
                default:
                    break;
            }

            ActionExecutedContext executed;
            try
            {
                executed = await next();
            }
            catch
            {
                // The action threw before producing any result - the
                // ExceptionHandlingMiddleware further up the pipeline will
                // turn this into the right HTTP response, but nothing here
                // was cacheable, so free the key up for a real retry.
                await idempotencyService.AbandonAsync(reservation.RecordId, CancellationToken.None);
                throw;
            }

            if (executed.Exception is not null && !executed.ExceptionHandled)
            {
                await idempotencyService.AbandonAsync(reservation.RecordId, CancellationToken.None);
                return;
            }

            if (executed.Result is ObjectResult { StatusCode: >= 200 and < 300 } objectResult && objectResult.Value is not null)
            {
                var responseJson = JsonSerializer.Serialize(objectResult.Value);

                await idempotencyService.CompleteAsync(
                    reservation.RecordId,
                    objectResult.StatusCode ?? StatusCodes.Status200OK,
                    responseJson,
                    "application/json; charset=utf-8",
                    CancellationToken.None);
            }
            else
            {
                // Anything else (a non-2xx result the action produced
                // itself, rather than via an exception) isn't safe to
                // treat as a cached success - let the caller retry.
                await idempotencyService.AbandonAsync(reservation.RecordId, CancellationToken.None);
            }
        }

        /// <summary>
        /// Hashes the action's bound arguments (i.e. the [FromBody] model,
        /// already parsed) rather than the raw request stream - equivalent
        /// JSON with different whitespace/property order still hashes the
        /// same, and there's no need to fight the body already having been
        /// consumed by model binding.
        ///
        /// Excludes <see cref="CancellationToken"/> - every action in this
        /// API takes one as a parameter (for <c>_mediator.Send</c>), MVC
        /// includes it in ActionArguments alongside the real body/route
        /// values, and it isn't part of the request's identity anyway: it
        /// carries a native WaitHandle that System.Text.Json can't
        /// serialize, so leaving it in blows up every idempotent request.
        /// </summary>
        private static string ComputeRequestHash(IDictionary<string, object?> actionArguments)
        {
            var canonical = JsonSerializer.Serialize(
                actionArguments
                    .Where(a => a.Value is not CancellationToken)
                    .OrderBy(a => a.Key, StringComparer.Ordinal)
                    .ToDictionary(a => a.Key, a => a.Value));

            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
            return Convert.ToHexString(bytes);
        }

        private static Guid? GetUserId(ClaimsPrincipal user)
        {
            var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }

        private static IActionResult BadRequest(string message) =>
            new ObjectResult(ApiResponse.Fail(message, statusCode: StatusCodes.Status400BadRequest))
            {
                StatusCode = StatusCodes.Status400BadRequest,
            };

        private static IActionResult Conflict(string message) =>
            new ObjectResult(ApiResponse.Fail(message, statusCode: StatusCodes.Status409Conflict))
            {
                StatusCode = StatusCodes.Status409Conflict,
            };
    }
}
