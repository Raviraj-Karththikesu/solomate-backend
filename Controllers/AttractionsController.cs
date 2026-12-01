using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Authorize]
[Route("api/v1/attractions")]
public sealed class AttractionsController : ControllerBase
{
    private readonly IAttractionService _attractionService;
    private readonly ITripPlanningCaller _caller;

    public AttractionsController(
        IAttractionService attractionService,
        ITripPlanningCaller caller)
    {
        _attractionService = attractionService;
        _caller = caller;
    }

    // GET: api/v1/attractions

    [HttpGet]
    public async Task<ActionResult<PagedResultDto<AttractionDto>>>
        SearchAttractions(
            [FromQuery] AttractionSearchRequest request,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        try
        {
            var result =
                await _attractionService.SearchAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ValidationException exception)
        {
            ModelState.AddModelError(
                string.Empty,
                exception.Message);

            return ValidationProblem(ModelState);
        }
    }

    // GET: api/v1/attractions/{attractionId}

    [HttpGet("{attractionId:guid}")]
    public async Task<ActionResult<AttractionDto>>
        GetAttraction(
            Guid attractionId,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        if (attractionId == Guid.Empty)
        {
            return BadRequest(
                "AttractionId must not be empty.");
        }

        var result =
            await _attractionService.GetByIdAsync(
                attractionId,
                cancellationToken);

        if (result is null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    // GET: api/v1/districts and api/v1/interests (read-only catalogues for pickers)

    [HttpGet("~/api/v1/districts")]
    public Task<ActionResult<IReadOnlyList<CatalogueItemDto>>> GetDistricts(
        CancellationToken cancellationToken) =>
        GetCatalogueAsync(_attractionService.GetDistrictsAsync, cancellationToken);

    [HttpGet("~/api/v1/interests")]
    public Task<ActionResult<IReadOnlyList<CatalogueItemDto>>> GetInterests(
        CancellationToken cancellationToken) =>
        GetCatalogueAsync(_attractionService.GetInterestsAsync, cancellationToken);

    private async Task<ActionResult<IReadOnlyList<CatalogueItemDto>>> GetCatalogueAsync(
        Func<CancellationToken, Task<IReadOnlyList<CatalogueItemDto>>> load,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);

        if (!userId.HasValue || userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        return Ok(await load(cancellationToken));
    }
}
