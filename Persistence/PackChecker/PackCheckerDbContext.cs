using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.PackChecker.Persistence;

// This optional module must never participate in the legacy modules' exact migration inventories.
public sealed class PackCheckerDbContext(DbContextOptions<PackCheckerDbContext> options) : DbContext(options)
{
    public DbSet<TravelerPackList> TravelerPackLists => Set<TravelerPackList>();

    public static PackCheckerDbContext Open(string connection) => new(new DbContextOptionsBuilder<PackCheckerDbContext>()
        .UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__PackCheckerMigrationsHistory")).Options);

    protected override void OnModelCreating(ModelBuilder model)
    {
        const string owner = "ExistingTraveler";
        model.SharedTypeEntity<Dictionary<string, object>>(owner, e =>
        {
            e.ToTable("Users", t => t.ExcludeFromMigrations());
            e.IndexerProperty<Guid>("UserId");
            e.HasKey("UserId");
        });
        var list = model.Entity<TravelerPackList>();
        list.ToTable("TravelerPackLists", t => t.HasCheckConstraint("CK_TravelerPackLists_TripJson", "ISJSON([TripJson]) = 1"));
        list.HasKey(x => x.TravelerId);
        list.Property(x => x.TravelerId).ValueGeneratedNever();
        list.Property(x => x.Revision).IsConcurrencyToken();
        list.HasOne(owner, null).WithMany().HasForeignKey(nameof(TravelerPackList.TravelerId)).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PackCheckerDesignFactory : IDesignTimeDbContextFactory<PackCheckerDbContext>
{
    public PackCheckerDbContext CreateDbContext(string[] args) => PackCheckerDbContext.Open(
        Environment.GetEnvironmentVariable("ConnectionStrings__SoloMate")
        ?? throw new InvalidOperationException("Set ConnectionStrings__SoloMate for Pack Checker schema tooling."));
}
