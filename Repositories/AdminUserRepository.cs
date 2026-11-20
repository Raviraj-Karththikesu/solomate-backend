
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
    }

    public async Task<PagedResult<UserSummary>> GetUsersAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page));

        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize));

        var query = _context.Users
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();

            query = query.Where(user =>
                user.FullName.Contains(keyword));
        }

        var totalCount = await query
            .CountAsync(cancellationToken);

        var offset = ((long)page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<UserSummary>
            {
                Items = Array.Empty<UserSummary>(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        var records = await query
            .OrderByDescending(user => user.CreatedAt)
            .ThenBy(user => user.UserId)
            .Skip((int)offset)
            .Take(pageSize)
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
            Page = page,
            PageSize = pageSize,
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
                user.Role,
                user.IsActive,
                user.IsEmailVerified,
                user.CreatedAt,
                user.UpdatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
            return null;

        return new UserAdminDto
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Role = user.Role.ToString(),
            IsActive = user.IsActive,
            IsEmailVerified = user.IsEmailVerified,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt
        };
    }
}
