using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class PersonalEmergencyContactConfiguration : IEntityTypeConfiguration<PersonalEmergencyContact>
{
    public void Configure(EntityTypeBuilder<PersonalEmergencyContact> entity)
    {
        entity.ToTable("PersonalEmergencyContacts", table =>
        {
            table.HasCheckConstraint(
                "CK_PersonalEmergencyContacts_Name_Nonblank",
                ProfileTextChecks.Nonblank(nameof(PersonalEmergencyContact.Name)));
            table.HasCheckConstraint(
                "CK_PersonalEmergencyContacts_PhoneNumber_Nonblank",
                ProfileTextChecks.Nonblank(nameof(PersonalEmergencyContact.PhoneNumber)));
            table.HasCheckConstraint(
                "CK_PersonalEmergencyContacts_CountryCode_Format",
                ProfileTextChecks.CountryCodeFormat);
        });

        entity.HasKey(x => x.ContactId);

        entity.Property(x => x.Name)
            .HasMaxLength(120)
            .IsRequired();

        entity.Property(x => x.PhoneNumber)
            .HasMaxLength(30)
            .IsRequired();

        entity.Property(x => x.CountryCode)
            .HasMaxLength(2)
            .IsFixedLength()
            .IsRequired();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.OwnerUserId);
    }
}
