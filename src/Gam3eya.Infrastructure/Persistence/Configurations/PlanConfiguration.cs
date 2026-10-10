using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans", table =>
        {
            table.HasCheckConstraint("CK_Plans_MonthlyPrice", "[MonthlyPrice] >= 0");
            table.HasCheckConstraint("CK_Plans_YearlyPrice", "[YearlyPrice] >= 0");
            table.HasCheckConstraint(
                "CK_Plans_MaxActiveGroups",
                "[MaxActiveGroups] IS NULL OR [MaxActiveGroups] > 0");
            table.HasCheckConstraint(
                "CK_Plans_MaxMembersPerGroup",
                "[MaxMembersPerGroup] IS NULL OR [MaxMembersPerGroup] > 0");
        });

        builder.Property(p => p.Code)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(p => p.Description)
            .HasMaxLength(500);

        builder.Property(p => p.MonthlyPrice)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(p => p.YearlyPrice)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(p => p.Currency)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(3);

        builder.HasIndex(p => p.Code)
            .IsUnique();

        builder.HasIndex(p => p.IsActive);
    }
}
