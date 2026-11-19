using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SoloMate.BuildingBlocks.Application.Exceptions;
using SoloMate.BuildingBlocks.Domain;

namespace SoloMate.Api.ExceptionHandling;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails problemDetails = CreateProblemDetails(httpContext, exception);

        if (problemDetails.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for request {TraceIdentifier}",
                httpContext.TraceIdentifier);
        }

        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/problem+json";
        await JsonSerializer.SerializeAsync(
            httpContext.Response.Body,
            problemDetails,
            problemDetails.GetType(),
            cancellationToken: cancellationToken);

        return true;
    }

    private ProblemDetails CreateProblemDetails(HttpContext context, Exception exception)
    {
        ProblemDetails details = exception switch
        {
            ValidationException validationException => new ValidationProblemDetails(
                validationException.Errors.ToDictionary(pair => pair.Key, pair => pair.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation failed",
                Type = "https://httpstatuses.com/400"
            },
            NotFoundException => Create(StatusCodes.Status404NotFound, "Resource not found", exception.Message),
            ConflictException => Create(StatusCodes.Status409Conflict, "Conflict", exception.Message),
            DomainException => Create(StatusCodes.Status422UnprocessableEntity, "Domain rule violation", exception.Message),
            BadHttpRequestException => Create(StatusCodes.Status400BadRequest, "Invalid request", exception.Message),
            _ => Create(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred",
                "The server could not process the request.")
        };

        details.Instance = context.Request.Path;
        details.Extensions["traceId"] = context.TraceIdentifier;
        return details;
    }

    private static ProblemDetails Create(int status, string title, string detail) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
        Type = $"https://httpstatuses.com/{status}"
    };
}
