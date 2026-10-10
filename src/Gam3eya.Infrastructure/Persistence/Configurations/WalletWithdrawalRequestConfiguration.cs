using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class WalletWithdrawalRequestConfiguration : IEntityTypeConfiguration<WalletWithdrawalRequest>
{
    public void Configure(EntityTypeBuilder<WalletWithdrawalRequest> builder)
    {
        builder.ToTable("WalletWithdrawalRequests", table =>
        {
            table.HasCheckConstraint("CK_WalletWithdrawalRequests_Amount", "[Amount] > 0");
        });

        builder.Property(w => w.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(w => w.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(w => w.Method)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(w => w.Destination)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(w => w.RejectionReason)
            .HasMaxLength(500);

        builder.HasIndex(w => w.UserId);
        builder.HasIndex(w => w.Status);

        builder.HasOne(w => w.User)
            .WithMany()
            .HasForeignKey(w => w.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(w => w.ReviewedByUser)
            .WithMany()
            .HasForeignKey(w => w.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(w => w.RowVersion)
            .IsRowVersion();
    }
}
