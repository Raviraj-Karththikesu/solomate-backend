using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class UserInterestConfiguration : IEntityTypeConfiguration<UserInterest>
{
    public void Configure(EntityTypeBuilder<UserInterest> entity)
    {
        entity.ToTable("UserInterests");

        entity.HasKey(x => new { x.UserId, x.InterestId });

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Interest>()
            .WithMany()
            .HasForeignKey(x => x.InterestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.InterestId);
    }
}
