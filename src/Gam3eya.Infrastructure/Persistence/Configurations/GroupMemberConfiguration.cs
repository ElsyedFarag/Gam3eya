using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class GroupMemberConfiguration
    : IEntityTypeConfiguration<GroupMember>
{
    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        builder.ToTable("GroupMembers", table =>
        {
            table.HasCheckConstraint(
                "CK_GroupMembers_ContributionAmount",
                "[ContributionAmount] >= 0");

            table.HasCheckConstraint(
                "CK_GroupMembers_CollectionOrder",
                "[CollectionOrder] >= 0");
        });

        builder.Property(m => m.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(m => m.JoinDate)
            .IsRequired();

        builder.Property(m => m.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(m => m.CollectionOrder)
            .IsRequired();

        builder.Property(m => m.ContributionAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.HasIndex(m => new { m.GroupId, m.UserId })
            .IsUnique();

        // Database-level backstop for the same rule AddMemberCommandHandler
        // already enforces in the Application layer: two Active members of
        // the same group can never share a CollectionOrder. The filter
        // excludes CollectionOrder = 0 (the "not yet assigned" default) and
        // non-Active members (Suspended/Withdrawn/Completed rows can keep
        // whatever order they had without blocking a new member from taking
        // that slot) - without it, this index would reject the second
        // never-assigned member outright.
        builder.HasIndex(m => new { m.GroupId, m.CollectionOrder })
            .IsUnique()
            .HasFilter("[CollectionOrder] > 0 AND [Status] = 'Active'")
            .HasDatabaseName("IX_GroupMembers_GroupId_CollectionOrder_ActiveUnique");

        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.Group)
            .WithMany(g => g.Members)
            .HasForeignKey(m => m.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
