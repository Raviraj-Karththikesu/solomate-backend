using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Services.ConnectMe;

namespace Solo_Mate_backend.Controllers.ConnectMe;

[AttributeUsage(AttributeTargets.Class)]
public sealed class ConnectMeApiAttribute :
    Attribute, IAsyncActionFilter, IExceptionFilter
{
    internal static Guid GetActor(ClaimsPrincipal principal)
    {
        var identifiers = principal.Claims
            .Where(claim =>
                claim.Type == ClaimTypes.NameIdentifier ||
                claim.Type == "sub")
            .Select(claim => claim.Value)
            .ToArray();

        if (principal.Identity?.IsAuthenticated != true ||
            identifiers.Length == 0 ||
            identifiers.Any(value =>
                !Guid.TryParse(value, out var id) ||
                id == Guid.Empty))
        {
            throw new UnauthorizedAccessException();
        }

        var ids = identifiers.Select(Guid.Parse)
            .Distinct()
            .ToArray();

        if (ids.Length != 1)
            throw new UnauthorizedAccessException();

        return ids[0];
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        context.HttpContext.Response.Headers["Cache-Control"] =
            "no-store";

        try
        {
            _ = GetActor(context.HttpContext.User);
        }
        catch (UnauthorizedAccessException)
        {
            context.Result = Problem(
                401, "Authentication required",
                "INVALID_IDENTITY");
            return;
        }

        await next();
    }

    public void OnException(ExceptionContext context)
    {
        var error = context.Exception;

        if (error is OperationCanceledException)
            return;

        context.HttpContext.Response.Headers["Cache-Control"] =
            "no-store";

        context.Result = error switch
        {
            ConnectMeDiscoveryApplicationService
                .TripMatchUnavailableException =>
                Problem(503, "Trip Match unavailable",
                    "TRIP_MATCH_UNAVAILABLE"),

            UnauthorizedAccessException =>
                Problem(403, "Access denied",
                    "ACCESS_DENIED"),

            ValidationException =>
                Problem(400, "Invalid request",
                    "VALIDATION_FAILED"),

            DbUpdateConcurrencyException =>
                Problem(409, "Request conflict",
                    "CONCURRENCY_CONFLICT"),

            NotSupportedException =>
                Problem(503, "Operation unavailable",
                    "OPERATION_UNAVAILABLE"),

            InvalidOperationException ex
                when ex.Message ==
                    "This message identifier has already been used." =>
                Problem(409, "Request conflict",
                    "REQUEST_CONFLICT"),

            _ => null
        };

        if (context.Result is not null)
            context.ExceptionHandled = true;
    }

    private static ObjectResult Problem(
        int status, string title, string code)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title
        };

        problem.Extensions["code"] = code;

        var result = new ObjectResult(problem)
        {
            StatusCode = status
        };

        result.ContentTypes.Add(
            "application/problem+json");

        return result;
    }
}