using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class GuarantorConfiguration : IEntityTypeConfiguration<Guarantor>
{
    public void Configure(EntityTypeBuilder<Guarantor> builder)
    {
        builder.ToTable("Guarantors");

        builder.Property(g => g.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(g => g.RejectionReason)
            .HasMaxLength(500);

        builder.Property(g => g.RevocationReason)
            .HasMaxLength(500);

        builder.HasOne(g => g.Group)
            .WithMany()
            .HasForeignKey(g => g.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(g => g.GroupMember)
            .WithMany()
            .HasForeignKey(g => g.GroupMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(g => g.GuarantorUser)
            .WithMany()
            .HasForeignKey(g => g.GuarantorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(g => g.RequestedByUser)
            .WithMany()
            .HasForeignKey(g => g.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(g => g.RevokedByUser)
            .WithMany()
            .HasForeignKey(g => g.RevokedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        // A member can have more than one guarantor over time (rejected/
        // revoked ones stay as history), but never two simultaneously
        // "live" (PendingConsent or Active) requests to the *same* person -
        // that's just a duplicate. Enforced with a filtered unique index
        // rather than application-only logic so it holds even under
        // concurrent requests.
        builder.HasIndex(g => new { g.GroupMemberId, g.GuarantorUserId })
            .HasDatabaseName("IX_Guarantors_GroupMemberId_GuarantorUserId_Live")
            .HasFilter("[Status] IN ('PendingConsent', 'Active')")
            .IsUnique();

        builder.HasIndex(g => g.GroupMemberId);
        builder.HasIndex(g => g.GuarantorUserId);
        builder.HasIndex(g => g.Status);

        builder.Property(g => g.RowVersion)
            .IsRowVersion();
    }
}
