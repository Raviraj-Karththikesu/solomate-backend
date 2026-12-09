using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.DTOs.PackChecker;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.PackChecker;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, Route("api/v1/me/pack-checker")]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[PackSchemaProblem]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PackCheckerController(IPackCheckerService service) : ControllerBase
{
    private bool TryTraveler(out Guid id)
    {
        id = Guid.Empty;
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        return subjects.Length == 1 && Guid.TryParse(subjects[0].Value, out id) && id != Guid.Empty;
    }

    [HttpGet]
    public async Task<ActionResult<PackListResponse>> Get(CancellationToken ct)
    {
        if (!TryTraveler(out var id)) return Unauthorized();
        return Ok(await service.ReadAsync(id, ct));
    }

    [HttpPut, RequestSizeLimit(PackRules.MaxBodyBytes)]
    [ProducesResponseType(typeof(PackListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PackListResponse>> Save(SavePackRequest request, CancellationToken ct)
    {
        if (!TryTraveler(out var id)) return Unauthorized();
        try { return Ok(await service.SaveAsync(id, request, ct)); }
        catch (ValidationException ex) { return Problem(statusCode: 400, title: ex.Message); }
        catch (PackRevisionConflictException ex) { return Problem(statusCode: 409, title: ex.Message); }
    }
}

public sealed class PackCheckerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) =>
        feature.Controllers.Add(typeof(PackCheckerController).GetTypeInfo());
}

internal sealed class PackSchemaProblemAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not PackSchemaUnavailableException) return;
        var result = new ObjectResult(new ProblemDetails { Status = 503, Title = "Pack Checker is temporarily unavailable." })
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable
        };
        result.ContentTypes.Add("application/problem+json");
        context.Result = result;
        context.ExceptionHandled = true;
    }
}
