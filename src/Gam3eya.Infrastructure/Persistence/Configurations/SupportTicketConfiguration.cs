using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("SupportTickets", table =>
        {
            table.HasCheckConstraint(
                "CK_SupportTickets_Rating",
                "[Rating] IS NULL OR ([Rating] >= 1 AND [Rating] <= 5)");
        });

        // The member-facing "TKT-000042" number - a database identity
        // column (SQL Server allows one per table, and the Guid primary
        // key isn't one) so it is sequential and race-free without the
        // app inventing its own counter. Unique-indexed because staff
        // search by it.
        builder.Property(t => t.Number)
            .ValueGeneratedOnAdd()
            .UseIdentityColumn();

        builder.HasIndex(t => t.Number).IsUnique();

        builder.Property(t => t.Subject)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(t => t.Category)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        // Deliberately stored as its underlying int, unlike Category and
        // Status above: the staff queue orders by Priority descending
        // (Urgent first), and a string-converted enum would sort
        // alphabetically instead ("Urgent" < "Normal" < "Low" < "High").
        builder.Property(t => t.Priority)
            .IsRequired();

        builder.Property(t => t.RatingComment)
            .HasMaxLength(1000);

        builder.Property(t => t.RowVersion)
            .IsRowVersion();

        // "My tickets" list, newest activity first.
        builder.HasIndex(t => new { t.UserId, t.LastMessageAt });

        // The staff queue: filter by status, then priority/oldest-first.
        builder.HasIndex(t => new { t.Status, t.Priority, t.LastMessageAt });

        builder.HasIndex(t => t.AssignedToUserId);

        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.AssignedToUser)
            .WithMany()
            .HasForeignKey(t => t.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(t => t.Messages)
            .WithOne(m => m.Ticket)
            .HasForeignKey(m => m.TicketId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
