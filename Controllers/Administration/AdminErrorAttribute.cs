using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.Services.Administration;

namespace Solo_Mate_backend.Controllers.Administration;

[AttributeUsage(AttributeTargets.Class)]
public sealed class AdminErrorAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not AdminRequestException error) return;
        var (status, title) = error.Failure switch
        {
            AdminFailure.Forbidden => (403, "Access denied."),
            AdminFailure.Conflict => (409, "The resource version or state has changed."),
            AdminFailure.Unavailable => (503, "Account status changes are unavailable."),
            _ => (400, "Invalid administration request.")
        };
        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        context.Result = new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
        context.ExceptionHandled = true;
    }
}
