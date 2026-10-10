using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class GroupConfiguration 
    : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.ToTable("Groups", table =>
        {
            table.HasCheckConstraint(
                "CK_Groups_Currency",
                "[Currency] IN ('EGP', 'USD', 'EUR', 'GBP')");

            table.HasCheckConstraint(
                "CK_Groups_ContributionAmount",
                "[ContributionAmount] > 0");

            table.HasCheckConstraint(
                "CK_Groups_DateRange",
                "[EndDate] IS NULL OR [EndDate] >= [StartDate]");
        });

        builder.Property(g => g.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(g => g.Description)
            .HasMaxLength(500);

        builder.Property(g => g.ContributionAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(g => g.Frequency)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(g => g.StartDate)
            .IsRequired();

        builder.Property(g => g.EndDate)
            .IsRequired(false);

        builder.Property(g => g.Currency)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(3);

        builder.Property(g => g.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.HasMany(g => g.Members)
            .WithOne(m => m.Group)
            .HasForeignKey(m => m.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(g => g.Name)
          .IsUnique();

        builder.HasIndex(g => g.Status);

        builder.HasIndex(g => g.StartDate);
    }
}
