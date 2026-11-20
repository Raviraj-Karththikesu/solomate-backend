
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
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(page),
                "Page must be greater than zero.");
        }

        if (pageSize < 1 || pageSize > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "Page size must be between 1 and 100.");
        }

        return await _repository.GetUsersAsync(
            search?.Trim(),
            page,
            pageSize,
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
            throw new NotFoundException("User not found.");
        }

        return user;
    }
}
