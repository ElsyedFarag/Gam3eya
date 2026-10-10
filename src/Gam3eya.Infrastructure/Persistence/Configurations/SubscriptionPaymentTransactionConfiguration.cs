using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class SubscriptionPaymentTransactionConfiguration
    : IEntityTypeConfiguration<SubscriptionPaymentTransaction>
{
    public void Configure(EntityTypeBuilder<SubscriptionPaymentTransaction> builder)
    {
        builder.ToTable("SubscriptionPaymentTransactions", table =>
        {
            table.HasCheckConstraint(
                "CK_SubscriptionPaymentTransactions_Amount",
                "[Amount] >= 0");
        });

        builder.Property(t => t.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(t => t.BillingCycle)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(10);

        builder.Property(t => t.Provider)
            .IsRequired()
            .HasConversion<string>()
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

        builder.Property(t => t.FailureReason)
            .HasMaxLength(500);

        builder.HasIndex(t => t.MerchantOrderId)
            .IsUnique();

        builder.HasIndex(t => t.Status);

        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Plan)
            .WithMany()
            .HasForeignKey(t => t.PlanId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(t => t.RowVersion)
            .IsRowVersion();
    }
}
