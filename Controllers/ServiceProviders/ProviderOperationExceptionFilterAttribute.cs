using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

public sealed class ProviderOperationExceptionFilterAttribute
    : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.ExceptionHandled ||
            context.Exception is not ProviderOperationException error)
        {
            return;
        }

        var status = error.Error switch
        {
            ProviderOperationError.Unauthenticated => 401,
            ProviderOperationError.Forbidden => 403,
            ProviderOperationError.NotFound => 404,
            ProviderOperationError.InvalidInput => 400,
            ProviderOperationError.Conflict => 409,
            ProviderOperationError.PolicyPending => 409,
            ProviderOperationError.PayloadTooLarge => 413,
            ProviderOperationError.UnsupportedMediaType => 415,
            ProviderOperationError.Unavailable => 503,
            _ => 0
        };

        if (status == 0)
        {
            return;
        }

        var title = error.Error switch
        {
            ProviderOperationError.Unauthenticated =>
                "Authentication required",

            ProviderOperationError.Forbidden =>
                "Access denied",

            ProviderOperationError.NotFound =>
                "Resource not found",

            ProviderOperationError.InvalidInput =>
                "Invalid request",

            ProviderOperationError.Conflict =>
                "Operation conflict",

            ProviderOperationError.PolicyPending =>
                "Provider operation policy pending",

            ProviderOperationError.PayloadTooLarge =>
                "File too large",

            ProviderOperationError.UnsupportedMediaType =>
                "File type not allowed",

            ProviderOperationError.Unavailable =>
                "Service unavailable",

            _ => "Provider operation failed"
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title
        };

        var result = new ObjectResult(problem)
        {
            StatusCode = status
        };

        result.ContentTypes.Add("application/problem+json");

        context.Result = result;
        context.ExceptionHandled = true;
    }
}
