using Microsoft.EntityFrameworkCore;

namespace SoloMate.BuildingBlocks.Infrastructure.Persistence;

/// <summary>Base context for module-owned persistence models.</summary>
public abstract class ModuleDbContext<TContext> : DbContext
    where TContext : DbContext
{
    protected ModuleDbContext(DbContextOptions<TContext> options)
        : base(options)
    {
    }
}
