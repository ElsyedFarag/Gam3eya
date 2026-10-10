using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration
    : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", table =>
        {
            table.HasCheckConstraint(
                "CK_Payments_Amount",
                "[Amount] > 0");
        });

        builder.Property(p => p.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(p => p.PaymentDate)
            .IsRequired();

        builder.Property(p => p.PaymentMethod)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(p => p.ReferenceNumber)
            .HasMaxLength(50);

        builder.Property(p => p.Notes)
            .HasMaxLength(500);

        builder.Property(p => p.RecordedByUserId)
            .IsRequired();

        builder.Property(p => p.IsReversed)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(p => p.ReversalReason)
            .HasMaxLength(500);

        builder.HasOne(p => p.Group)
            .WithMany(g => g.Payments)
            .HasForeignKey(p => p.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.GroupMember)
            .WithMany()
            .HasForeignKey(p => p.GroupMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.RecordedByUser)
            .WithMany()
            .HasForeignKey(p => p.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.ReversedByUser)
            .WithMany()
            .HasForeignKey(p => p.ReversedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.GroupId);

        builder.HasIndex(p => p.GroupMemberId);

        builder.HasIndex(p => p.RecordedByUserId);

        builder.HasIndex(p => p.PaymentDate);

        builder.HasIndex(p => p.IsReversed);

        builder.Property(p => p.RowVersion)
            .IsRowVersion();
    }
}
