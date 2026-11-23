using System.Reflection;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Services.Administration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers.Administration;

[NonController]
[AdminCategoryExceptionFilter]
[ApiController]
[Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
[Route("api/v1/admin/service-categories")]
public sealed class AdminCategoriesController(
    IAdminCategoryService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminCategoryDto>>> List(
        [FromQuery] AdminCategoryQuery query, CancellationToken ct)
        => Ok(await service.ListAsync(User, query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminCategoryDto>> Get(
        Guid id, CancellationToken ct)
        => Ok(await service.GetAsync(User, id, ct));

    [HttpPost]
    public async Task<ActionResult<AdminCategoryDto>> Create(
        [FromBody] AdminCategoryCreateRequest request, CancellationToken ct)
    {
        var result = await service.CreateAsync(User, request, ct);

        return CreatedAtAction(
            nameof(Get), new { id = result.CategoryId }, result);
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<AdminCategoryDto>> Update(
        Guid id, [FromBody] AdminCategoryUpdateRequest request,
        CancellationToken ct)
        => Ok(await service.UpdateAsync(User, id, request, ct));

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<AdminCategoryDto>> SetStatus(
        Guid id, [FromBody] AdminCategoryStatusRequest request,
        CancellationToken ct)
        => Ok(await service.SetStatusAsync(User, id, request, ct));
}

[AttributeUsage(AttributeTargets.Class)]
internal sealed class AdminCategoryExceptionFilterAttribute
    : Attribute, IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var response = context.Exception switch
        {
            AdminRequestException
            {
                Failure: AdminFailure.InvalidInput
            } => (400, "Invalid category request."),

            AdminRequestException
            {
                Failure: AdminFailure.Forbidden
            } => (403, "Administrative access denied."),

            NotFoundException =>
                (404, "Service category not found."),

            AdminRequestException
            {
                Failure: AdminFailure.Conflict
            } => (409, "Category operation conflicts with the current state."),

            _ => (0, string.Empty)
        };

        if (response.Item1 == 0)
            return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = response.Item1,
            Title = response.Item2
        })
        {
            StatusCode = response.Item1
        };

        context.ExceptionHandled = true;
    }
}

public sealed class DevelopmentCategoryControllers
    : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(
        IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        var controller = typeof(AdminCategoriesController).GetTypeInfo();

        if (!feature.Controllers.Contains(controller))
            feature.Controllers.Add(controller);
    }
}
