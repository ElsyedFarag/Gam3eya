using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("PushSubscriptions");

        builder.Property(s => s.Endpoint)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(s => s.P256dh)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(s => s.Auth)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(s => s.UserAgent)
            .HasMaxLength(300);

        // A given browser subscription (Endpoint) is only ever one row -
        // SubscribeToPushCommandHandler upserts against this, which is
        // also what makes re-subscribing (e.g. permission re-granted
        // after being revoked) idempotent instead of piling up duplicates.
        builder.HasIndex(s => s.Endpoint).IsUnique();
        builder.HasIndex(s => s.UserId);

        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
