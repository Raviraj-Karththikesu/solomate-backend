using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ExternalIdentityConfiguration
    : IEntityTypeConfiguration<ExternalIdentity>
{
    public void Configure(EntityTypeBuilder<ExternalIdentity> entity)
    {
        entity.ToTable("ExternalIdentities");

        entity.HasKey(identity => identity.IdentityId);

        entity.Property(identity => identity.Provider)
            .IsRequired()
            .HasMaxLength(50);

        entity.Property(identity => identity.ProviderSubject)
            .IsRequired()
            .HasMaxLength(256)
            .UseCollation("Latin1_General_100_BIN2");

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(identity => identity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(identity => new
        {
            identity.Provider,
            identity.ProviderSubject
        }).IsUnique();

        entity.HasIndex(identity => identity.UserId);
    }
}
