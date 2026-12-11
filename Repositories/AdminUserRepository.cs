
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminUserRepository
    : IAdminUserRepository
{
    private readonly AppDbContext _context;

    public AdminUserRepository(AppDbContext context)
    {
        _context = context;
    }public async Task<PagedResult<UserSummary>> GetUsersAsync(
        AdminUserListQuery filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.Page < 1)
            throw new ArgumentOutOfRangeException(
                nameof(filter.Page));

        if (filter.PageSize < 1 || filter.PageSize > 100)
            throw new ArgumentOutOfRangeException(
                nameof(filter.PageSize));

        if (filter.Sort is not ("newest" or "oldest"))
            throw new ArgumentException(
                "Invalid sorting option.",
                nameof(filter.Sort));

        var query = _context.Users.AsNoTracking().Where(u => !u.Email.EndsWith("@solomate.local")); // built-in system chat accounts

        // Search by full name
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var keyword = filter.Search.Trim();

            query = query.Where(user =>
                user.FullName.Contains(keyword) || user.Email.Contains(keyword));
        }

        // Filter by user role
        if (filter.Role.HasValue)
        {
            query = query.Where(user =>
                user.Role == filter.Role.Value);
        }

        // Filter by account status
        if (filter.IsActive.HasValue)
        {
            query = query.Where(user =>
                user.IsActive == filter.IsActive.Value);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        // Sorting
        var orderedQuery = filter.Sort == "oldest"
            ? query.OrderBy(user => user.CreatedAt)
                .ThenBy(user => user.UserId)
            : query.OrderByDescending(user => user.CreatedAt)
                .ThenBy(user => user.UserId);

        // Pagination
        var offset = ((long)filter.Page - 1)
            * filter.PageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<UserSummary>
            {
                Items = Array.Empty<UserSummary>(),
                Page = filter.Page,
                PageSize = filter.PageSize,
                TotalCount = totalCount
            };
        }

        var records = await orderedQuery
            .Skip((int)offset)
            .Take(filter.PageSize)
            .Select(user => new
            {
                user.UserId,
                user.FullName,
                user.Role,
                user.IsActive,
                user.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var users = records.Select(user => new UserSummary
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Role = user.Role.ToString(),
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        }).ToList();

        return new PagedResult<UserSummary>
        {
            Items = users,
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<UserAdminDto?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Where(user => user.UserId == userId)
            .Select(user => new
            {
                user.UserId,
                user.FullName,
                user.Email,
                user.Role,
                user.IsActive,
                user.IsEmailVerified,
                user.CreatedAt,
                user.UpdatedAt,
                user.RowVersion
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
            return null;

        return new UserAdminDto
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role.ToString(),
            IsActive = user.IsActive,
            IsEmailVerified = user.IsEmailVerified,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            Version = user.RowVersion
        };
    }
}
