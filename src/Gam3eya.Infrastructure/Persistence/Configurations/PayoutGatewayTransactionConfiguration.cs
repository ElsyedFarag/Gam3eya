using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PayoutGatewayTransactionConfiguration : IEntityTypeConfiguration<PayoutGatewayTransaction>
{
    public void Configure(EntityTypeBuilder<PayoutGatewayTransaction> builder)
    {
        builder.ToTable("PayoutGatewayTransactions", table =>
        {
            table.HasCheckConstraint(
                "CK_PayoutGatewayTransactions_Amount",
                "[Amount] > 0");
        });

        builder.Property(t => t.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(t => t.Issuer)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(t => t.Msisdn)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(t => t.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.ProviderTransactionId)
            .HasMaxLength(100);

        // Unique once set (Paymob's own transaction id can never legitimately
        // repeat across two different rows here) - filtered so multiple still-pending
        // rows with a NULL ProviderTransactionId never collide. Also gives the webhook
        // handler's own "has this provider transaction id already been used" check an
        // index to use instead of a table scan.
        builder.HasIndex(t => t.ProviderTransactionId)
            .IsUnique()
            .HasFilter("[ProviderTransactionId] IS NOT NULL");

        builder.Property(t => t.ProviderStatusCode)
            .HasMaxLength(20);

        builder.Property(t => t.ProviderStatusDescription)
            .HasMaxLength(500);

        // Every disbursement attempt gets its own unique ClientReference
        // (see the entity's doc comment) - unique here as a database-level
        // guarantee that two attempts can never accidentally collide on
        // the same reference sent to Paymob.
        builder.HasIndex(t => t.ClientReference)
            .IsUnique();

        builder.HasIndex(t => new { t.PayoutId, t.Status });

        builder.HasOne(t => t.Payout)
            .WithMany()
            .HasForeignKey(t => t.PayoutId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(t => t.RowVersion)
            .IsRowVersion();
    }
}
