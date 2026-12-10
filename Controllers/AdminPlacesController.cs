using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Services.Administration;

namespace Solo_Mate_backend.Controllers.Administration;

/// <summary>
/// Catalogue place management (the places Trip Planning and Local Lens share).
/// Activated with the other administration controllers; system administrators only.
/// </summary>
[NonController]
[AdminPlaceExceptionFilter]
[ApiController]
[Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
[Route("api/v1/admin/places")]
public sealed class AdminPlacesController(IAdminPlaceService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminPlaceDto>>> List(
        [FromQuery] AdminPlaceQuery query, CancellationToken ct) =>
        Ok(await service.ListAsync(User, query, ct));

    /// <summary>Active districts for the place form.</summary>
    [HttpGet("districts")]
    public async Task<ActionResult<IReadOnlyList<AdminDistrictDto>>> Districts(CancellationToken ct) =>
        Ok(await service.ListDistrictsAsync(User, ct));

    /// <summary>Active interests for the place form's tag picker.</summary>
    [HttpGet("interests")]
    public async Task<ActionResult<IReadOnlyList<AdminInterestDto>>> Interests(CancellationToken ct) =>
        Ok(await service.ListInterestsAsync(User, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminPlaceDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await service.GetAsync(User, id, ct));

    [HttpPost]
    public async Task<ActionResult<AdminPlaceDto>> Create(
        [FromBody] AdminPlaceWriteRequest request, CancellationToken ct)
    {
        var result = await service.CreateAsync(User, request, ct);

        return CreatedAtAction(nameof(Get), new { id = result.AttractionId }, result);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AdminPlaceDto>> Update(
        Guid id, [FromBody] AdminPlaceWriteRequest request, CancellationToken ct) =>
        Ok(await service.UpdateAsync(User, id, request, ct));

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<AdminPlaceDto>> SetStatus(
        Guid id, [FromBody] AdminPlaceStatusRequest request, CancellationToken ct) =>
        Ok(await service.SetStatusAsync(User, id, request, ct));
}

[AttributeUsage(AttributeTargets.Class)]
internal sealed class AdminPlaceExceptionFilterAttribute : Attribute, IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var response = context.Exception switch
        {
            AdminRequestException { Failure: AdminFailure.InvalidInput } => (400, "Invalid place request."),
            AdminRequestException { Failure: AdminFailure.Forbidden } => (403, "Administrative access denied."),
            NotFoundException => (404, "Place not found."),
            AdminRequestException { Failure: AdminFailure.Conflict } =>
                (409, "A place with this name already exists in that district."),
            _ => (0, string.Empty)
        };

        if (response.Item1 == 0)
        {
            return;
        }

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = response.Item1,
            Title = response.Item2,
            Instance = context.HttpContext.Request.Path
        })
        {
            StatusCode = response.Item1
        };
        context.ExceptionHandled = true;
    }
}
