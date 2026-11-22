
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class AdminUserService
    : IAdminUserService
{
    private readonly IAdminUserRepository _repository;

    public AdminUserService(
        IAdminUserRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<UserSummary>> GetUsersAsync(
        AdminUserListQuery filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.Page < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(filter.Page),
                "Page must be greater than zero.");
        }

        if (filter.PageSize < 1 ||
            filter.PageSize > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(filter.PageSize),
                "Page size must be between 1 and 100.");
        }

        if (filter.Role.HasValue &&
            !Enum.IsDefined(filter.Role.Value))
        {
            throw new ArgumentException(
                "Invalid user role.",
                nameof(filter.Role));
        }

        if (filter.Sort is not ("newest" or "oldest"))
        {
            throw new ArgumentException(
                "Invalid sorting option.",
                nameof(filter.Sort));
        }

        var validatedFilter = new AdminUserListQuery
        {
            Search = filter.Search?.Trim(),
            Role = filter.Role,
            IsActive = filter.IsActive,
            Sort = filter.Sort,
            Page = filter.Page,
            PageSize = filter.PageSize
        };

        return await _repository.GetUsersAsync(
            validatedFilter,
            cancellationToken);
    }

    public async Task<UserAdminDto> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid user ID is required.",
                nameof(userId));
        }

        var user = await _repository.GetUserByIdAsync(
            userId,
            cancellationToken);

        if (user is null)
        {
            throw new NotFoundException(
                "User not found.");
        }

        return user;
    }
}
