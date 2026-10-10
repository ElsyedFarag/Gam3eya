using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PayoutConfiguration
    : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> builder)
    {
        builder.ToTable("Payouts", table =>
        {
            table.HasCheckConstraint(
                "CK_Payouts_Amount",
                "[Amount] > 0");
        });

        builder.Property(p => p.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(p => p.PayoutDate)
            .IsRequired();

        builder.Property(p => p.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(p => p.PaymentMethod)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(p => p.ReferenceNumber)
            .HasMaxLength(50);

        builder.Property(p => p.Notes)
            .HasMaxLength(500);

        builder.Property(p => p.CancellationReason)
            .HasMaxLength(500);

        builder.Property(p => p.RecipientWalletNumber)
            .HasMaxLength(20);

        builder.HasOne(p => p.Group)
            .WithMany()
            .HasForeignKey(p => p.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.GroupCycle)
            .WithMany()
            .HasForeignKey(p => p.GroupCycleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.BeneficiaryMember)
            .WithMany()
            .HasForeignKey(p => p.BeneficiaryMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.RecordedByUser)
            .WithMany()
            .HasForeignKey(p => p.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.CancelledByUser)
            .WithMany()
            .HasForeignKey(p => p.CancelledByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.GroupId);

        builder.HasIndex(p => p.GroupCycleId);

        builder.HasIndex(p => p.BeneficiaryMemberId);

        builder.HasIndex(p => p.RecordedByUserId);

        builder.HasIndex(p => p.CancelledByUserId);

        builder.HasIndex(p => p.PayoutDate);

        builder.HasIndex(p => new
        {
            p.GroupCycleId,
            p.Status
        });

        builder.Property(p => p.RowVersion)
            .IsRowVersion();
    }
}
