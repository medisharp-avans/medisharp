using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Server.Exceptions
{
    /// <summary>
    /// Turns the exceptions of the services into one HTTP answer (ProblemDetails) for all controllers,
    /// so controllers need no try/catch. The services write their messages for the user, in Dutch;
    /// the message is sent along as <c>detail</c>, which the client shows (messageOf in the client).
    /// </summary>
    /// <remarks>
    /// <list type="table">
    /// <item><term><see cref="ArgumentException"/></term><description>400: invalid input.</description></item>
    /// <item><term><see cref="KeyNotFoundException"/></term><description>404: something does not exist.</description></item>
    /// <item><term><see cref="SlotUnavailableException"/></term><description>409: the time slot is taken.</description></item>
    /// <item><term><see cref="InvalidOperationException"/></term><description>409: not allowed in the current state.</description></item>
    /// <item><term><see cref="AccountLockedException"/></term><description>423: the account is blocked (BEH-03).</description></item>
    /// <item><term><see cref="EmailDeliveryException"/></term><description>503: the email could not be sent (logged).</description></item>
    /// <item><term>anything else</term><description>500 with a fixed message and the trace id; only the exception type is logged.</description></item>
    /// </list>
    /// </remarks>
    public class ApiExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var (status, title, detail) = Map(exception);

            if (exception is EmailDeliveryException)
                logger.LogError(exception, "Sending an email failed. Check the SMTP settings (SMTP__Username must be a full email address).");
            else if (status >= StatusCodes.Status500InternalServerError)
                // Only the exception type, the matched endpoint and the trace id: the exception text and the raw
                // request path can contain patient values (no personal data in logs, DoD 18).
                logger.LogError("An unexpected API error occurred ({ExceptionType}) on {Endpoint}. TraceId: {TraceId}",
                    exception.GetType().Name, httpContext.GetEndpoint()?.DisplayName ?? "unknown endpoint", httpContext.TraceIdentifier);

            var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
            if (status >= StatusCodes.Status500InternalServerError)
                problem.Extensions["traceId"] = httpContext.TraceIdentifier;

            httpContext.Response.StatusCode = status;
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = problem
            });
        }

        /// <summary>The status code, title and detail for an exception. The order matters: subclasses first.</summary>
        public static (int Status, string Title, string? Detail) Map(Exception exception) => exception switch
        {
            SlotUnavailableException => (StatusCodes.Status409Conflict, "Tijdslot niet beschikbaar", exception.Message),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Geen toegang", exception.Message),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Niet gevonden", exception.Message),
            ArgumentException => (StatusCodes.Status400BadRequest, "Ongeldige invoer", exception.Message),
            InvalidOperationException => (StatusCodes.Status409Conflict, "Niet mogelijk", exception.Message),
            AccountLockedException => (StatusCodes.Status423Locked, "Account geblokkeerd", ErrorResponseDTO.AccountLocked.Message),
            EmailDeliveryException => (StatusCodes.Status503ServiceUnavailable, "E-mail niet verstuurd",
                "De e-mail kon niet worden verstuurd. Probeer het later opnieuw."),
            _ => (StatusCodes.Status500InternalServerError, "Er is iets misgegaan",
                "De aanvraag kon niet worden verwerkt. Probeer het later opnieuw.")
        };
    }
}
