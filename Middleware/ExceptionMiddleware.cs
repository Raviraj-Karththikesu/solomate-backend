using Microsoft.AspNetCore.Mvc;

namespace Solo_Mate_backend.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(
        RequestDelegate next,
        ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
                throw;

            var (statusCode, title, detail) = ex switch
            {
                Exceptions.NotFoundException => (
                    StatusCodes.Status404NotFound,
                    "Resource Not Found",
                    ex.Message),
                _ => (
                    StatusCodes.Status500InternalServerError,
                    "Internal Server Error",
                    "An unexpected error occurred.")
            };

            if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(ex, "Unhandled API exception. Trace ID: {TraceId}",
                    context.TraceIdentifier);
            }
            else
            {
                _logger.LogWarning(ex, "API request failed with status {StatusCode}. Trace ID: {TraceId}",
                    statusCode, context.TraceIdentifier);
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;

            var response = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = context.Request.Path
            };

            response.Extensions["traceId"] =
                context.TraceIdentifier;

            await context.Response.WriteAsJsonAsync(
                response,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: context.RequestAborted);
        }
    }
}
