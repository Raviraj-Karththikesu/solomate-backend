using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ChangeFeedConfiguration : IEntityTypeConfiguration<ChangeFeed>
{
    public void Configure(EntityTypeBuilder<ChangeFeed> entity)
    {
        entity.ToTable("ChangeFeeds", table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeFeeds_EventType",
                ProfileTextChecks.Nonblank("EventType") + " AND [EventType] NOT LIKE '%[^ -~]%'");
            table.HasCheckConstraint(
                "CK_ChangeFeeds_Sequence",
                "[ChangeSequence] > 0");
            table.HasCheckConstraint(
                "CK_ChangeFeeds_PayloadJson",
                "ISJSON([PayloadJson]) = 1");
            table.HasCheckConstraint(
                "CK_ChangeFeeds_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => x.ChangeId);

        entity.Property(x => x.EventType)
            .IsUnicode(false)
            .HasMaxLength(40)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.PayloadJson)
            .HasColumnType("nvarchar(max)");

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<Connection>()
            .WithMany()
            .HasForeignKey(x => x.ConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AudienceUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => new { x.ConnectionId, x.MessageId })
            .HasPrincipalKey(x => new { x.ConnectionId, x.MessageId })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.ConnectionId, x.ChangeSequence })
            .IsUnique();
    }
}
