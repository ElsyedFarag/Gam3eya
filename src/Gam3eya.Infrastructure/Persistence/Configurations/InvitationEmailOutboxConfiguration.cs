using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class InvitationEmailOutboxConfiguration : IEntityTypeConfiguration<InvitationEmailOutbox>
{
    public void Configure(EntityTypeBuilder<InvitationEmailOutbox> builder)
    {
        builder.ToTable("InvitationEmailOutbox");

        builder.Property(o => o.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(o => o.LastError)
            .HasMaxLength(500);

        // One email per invitation: makes enqueueing idempotent and stops a
        // retry of the import commit from double-mailing the same invitee.
        builder.HasIndex(o => o.InvitationId).IsUnique();

        // The dispatcher's only query: oldest Pending first.
        builder.HasIndex(o => new { o.Status, o.CreatedAt });

        builder.HasOne(o => o.Invitation)
            .WithMany()
            .HasForeignKey(o => o.InvitationId)
            .OnDelete(DeleteBehavior.Cascade);

        // Mirrors Invitation's soft-delete filter through the required
        // navigation (same reason as Guarantor/PaymentGatewayTransaction in
        // Gam3eyaDbContext) - otherwise EF warns the filter "will not be
        // applied" to this dependent.
        builder.HasQueryFilter(o => !o.Invitation.IsDeleted);
    }
}
