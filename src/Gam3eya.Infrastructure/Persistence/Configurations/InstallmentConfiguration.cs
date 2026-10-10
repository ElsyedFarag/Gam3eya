using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class InstallmentConfiguration
    : IEntityTypeConfiguration<Installment>
{
    public void Configure(EntityTypeBuilder<Installment> builder)
    {
        builder.ToTable("Installments", table =>
        {
            table.HasCheckConstraint(
                "CK_Installments_Amount",
                "[Amount] > 0");

            table.HasCheckConstraint(
                "CK_Installments_PaidAmount",
                "[PaidAmount] >= 0");

            table.HasCheckConstraint(
                "CK_Installments_PaidAmountNotExceedAmount",
                "[PaidAmount] <= [Amount]");
        });

        builder.Property(i => i.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(i => i.PaidAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(i => i.DueDate)
            .IsRequired();

        builder.Property(i => i.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(i => i.PaidAt)
            .IsRequired(false);

        builder.Property(i => i.ReminderSentAt)
            .IsRequired(false);

        builder.Property(i => i.DueNotificationSentAt)
            .IsRequired(false);

        builder.HasOne(i => i.GroupCycle)
            .WithMany(gc => gc.Installments)
            .HasForeignKey(i => i.GroupCycleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(i => i.Group)
            .WithMany(g => g.Installments)
            .HasForeignKey(i => i.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.GroupMember)
           .WithMany(g => g.Installments)
           .HasForeignKey(i => i.GroupMemberId)
           .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => new { i.GroupCycleId, i.GroupMemberId })
            .IsUnique();

        builder.HasIndex(i => i.Status);

        builder.HasIndex(i => i.DueDate);

        builder.Property(i => i.RowVersion)
            .IsRowVersion();
    }
}
