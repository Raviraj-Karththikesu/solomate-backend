using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

// Disabled until shared category authorization,
// authentication and database integration are approved.
[NonController]
[ProviderOperationExceptionFilter]
[ApiController]
[Authorize(Roles = "SERVICE_PROVIDER")]
[Route("api/v1/service-categories")]
public sealed class ServiceCategoriesController : ControllerBase
{
    private readonly IServiceCategoryService _categoryService;
    private readonly IProviderAccountService _accountService;

    public ServiceCategoriesController(
        IServiceCategoryService categoryService,
        IProviderAccountService accountService)
    {
        _categoryService = categoryService;
        _accountService = accountService;
    }

    [HttpGet]
    public async Task<IActionResult> GetActiveCategories(
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Unauthorized();

        var subjects = User.FindAll("sub").ToArray();

        if (subjects.Length != 1 ||
            !Guid.TryParse(subjects[0].Value, out var userId) ||
            userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var account = await _accountService.GetOwnAccountAsync(
            userId, cancellationToken);

        if (account is null)
            return Forbid();

        var categories = await _categoryService
            .GetActiveCategoriesAsync(cancellationToken);

        return Ok(
            ApiResponse<IReadOnlyList<ServiceCategoryDto>>
                .Succeeded(categories));
    }
}
