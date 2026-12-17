namespace CMS.API.Infrastructure;

/// <summary>
/// Catches every exception a controller or repository does not handle itself: the full exception goes to the
/// server log, and the client gets a 500 with a generic message only (no stack trace, SQL or connection details).
/// Responses that are returned rather than thrown (400 validation, 401, 403, 404, 409) pass through untouched.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    /// <summary>Shown to the user as is by the Angular client, so it is in Traditional Chinese.</summary>
    public const string GenericMessage = "系統發生未預期的錯誤，請稍後再試。";

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        // BadHttpRequestException is the client's fault and carries its own 4xx status, which the server applies.
        catch (Exception ex) when (ex is not BadHttpRequestException)
        {
            logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

            if (context.Response.HasStarted)
            {
                // Part of the response is already sent; it cannot be replaced, so let the server abort it.
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { message = GenericMessage }, context.RequestAborted);
        }
    }
}
