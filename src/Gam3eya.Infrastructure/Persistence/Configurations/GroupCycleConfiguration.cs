using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class GroupCycleConfiguration
    : IEntityTypeConfiguration<GroupCycle>
{
    public void Configure(EntityTypeBuilder<GroupCycle> builder)
    {
        builder.ToTable("GroupCycles", table =>
        {
            table.HasCheckConstraint(
                "CK_GroupCycles_CycleNumber",
                "[CycleNumber] > 0");

            table.HasCheckConstraint(
                "CK_GroupCycles_ExpectedPayoutAmount",
                "[ExpectedPayoutAmount] > 0");

            table.HasCheckConstraint(
                "CK_GroupCycles_DateRange",
                "[DueDate] >= [StartDate]");
        });

        builder.Property(c => c.CycleNumber)
            .IsRequired();

        builder.Property(c => c.StartDate)
            .IsRequired();

        builder.Property(c => c.DueDate)
            .IsRequired();

        builder.Property(c => c.ExpectedPayoutAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(c => c.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.HasIndex(c => new { c.GroupId, c.CycleNumber })
            .IsUnique();

        builder.HasIndex(c => c.Status);

        builder.HasIndex(c => c.DueDate);

        builder.HasOne(c => c.Group)
            .WithMany(g => g.Cycles)
            .HasForeignKey(c => c.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.BeneficiaryMember)
            .WithMany()
            .HasForeignKey(c => c.BeneficiaryMemberId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
