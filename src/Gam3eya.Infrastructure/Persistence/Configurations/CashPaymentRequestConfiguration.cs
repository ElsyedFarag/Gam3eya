using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class CashPaymentRequestConfiguration : IEntityTypeConfiguration<CashPaymentRequest>
{
    public void Configure(EntityTypeBuilder<CashPaymentRequest> builder)
    {
        builder.ToTable("CashPaymentRequests", table =>
        {
            table.HasCheckConstraint(
                "CK_CashPaymentRequests_Amount",
                "[Amount] > 0");
        });

        builder.Property(r => r.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(r => r.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(r => r.AllocationsJson)
            .IsRequired();

        builder.Property(r => r.Notes)
            .HasMaxLength(500);

        builder.Property(r => r.RejectionReason)
            .HasMaxLength(500);

        // Fast "pending requests for this group" lookups drive the
        // collector/manager queue - the whole point of this feature.
        builder.HasIndex(r => new { r.GroupId, r.Status });

        builder.HasIndex(r => new { r.GroupMemberId, r.Status });

        builder.HasOne(r => r.Group)
            .WithMany()
            .HasForeignKey(r => r.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.GroupMember)
            .WithMany()
            .HasForeignKey(r => r.GroupMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.RequestedByUser)
            .WithMany()
            .HasForeignKey(r => r.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // A Payment is never deleted (business rule), so Restrict here
        // can never actually be hit in practice - kept for the same
        // defensive consistency as PaymentGatewayTransactionConfiguration.
        builder.HasOne(r => r.Payment)
            .WithMany()
            .HasForeignKey(r => r.PaymentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasOne(r => r.ConfirmedByUser)
            .WithMany()
            .HasForeignKey(r => r.ConfirmedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasOne(r => r.RejectedByUser)
            .WithMany()
            .HasForeignKey(r => r.RejectedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.Property(r => r.RowVersion)
            .IsRowVersion();
    }
}
