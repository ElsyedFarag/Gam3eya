using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKey>
{
    public void Configure(EntityTypeBuilder<IdempotencyKey> builder)
    {
        builder.ToTable("IdempotencyKeys");

        builder.Property(k => k.Key)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(k => k.RequestPath)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(k => k.HttpMethod)
            .IsRequired()
            .HasMaxLength(10);

        builder.Property(k => k.RequestBodyHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(k => k.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(k => k.ResponseContentType)
            .HasMaxLength(100);

        builder.Property(k => k.ResponseBody)
            .HasColumnType("nvarchar(max)");

        // The tuple that actually makes concurrent duplicate submissions
        // safe: the *second* concurrent insert for the same key fails on
        // this constraint at the database level, not on anything the
        // application checked a moment earlier (which could already be
        // stale by the time it writes).
        builder.HasIndex(k => new { k.UserId, k.HttpMethod, k.RequestPath, k.Key })
            .IsUnique();

        builder.HasIndex(k => k.ExpiresAt);

        builder.HasOne(k => k.User)
            .WithMany()
            .HasForeignKey(k => k.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(k => k.RowVersion)
            .IsRowVersion();
    }
}
