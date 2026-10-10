using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PaymentAllocationConfiguration
    : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("PaymentAllocations", table =>
        {
            table.HasCheckConstraint(
                "CK_PaymentAllocations_AllocatedAmount",
                "[AllocatedAmount] > 0");
        });

        builder.Property(pa => pa.AllocatedAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.HasOne(pa => pa.Payment)
            .WithMany(p => p.PaymentAllocations)
            .HasForeignKey(pa => pa.PaymentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(pa => pa.Installment)
            .WithMany(i => i.PaymentAllocations)
            .HasForeignKey(pa => pa.InstallmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(pa => pa.PaymentId);

        builder.HasIndex(pa => pa.InstallmentId);

        builder.HasIndex(pa => new
        {
            pa.PaymentId,
            pa.InstallmentId
        })
        .IsUnique();
    }
}