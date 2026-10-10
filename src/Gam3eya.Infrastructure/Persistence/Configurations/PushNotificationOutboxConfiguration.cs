using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PushNotificationOutboxConfiguration : IEntityTypeConfiguration<PushNotificationOutbox>
{
    public void Configure(EntityTypeBuilder<PushNotificationOutbox> builder)
    {
        builder.ToTable("PushNotificationOutbox");

        builder.Property(m => m.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(m => m.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(m => m.Body)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(m => m.Url)
            .HasMaxLength(300);

        builder.Property(m => m.LastError)
            .HasMaxLength(500);

        builder.Property(m => m.AttemptCount)
            .IsRequired();

        builder.HasIndex(m => m.Status);
        builder.HasIndex(m => m.UserId);

        // Restrict, not Cascade, matching ExternalMessageConfiguration -
        // this is a record of a notification that was (or is queued to
        // be) sent, not session/device state, so it's kept even if the
        // user row is ever hard-deleted rather than disappearing with it.
        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
