using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class SupportTicketMessageConfiguration : IEntityTypeConfiguration<SupportTicketMessage>
{
    public void Configure(EntityTypeBuilder<SupportTicketMessage> builder)
    {
        builder.ToTable("SupportTicketMessages");

        builder.Property(m => m.Body)
            .IsRequired()
            .HasMaxLength(4000);

        builder.HasIndex(m => new { m.TicketId, m.CreatedAt });

        // Restrict, not cascade: the ticket -> messages cascade above is
        // the only cascading path, and a second one through the sender
        // (Users -> messages) would give SQL Server multiple cascade paths.
        builder.HasOne(m => m.Sender)
            .WithMany()
            .HasForeignKey(m => m.SenderUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
