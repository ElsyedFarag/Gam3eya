using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class KycVerificationConfiguration : IEntityTypeConfiguration<KycVerification>
{
    public void Configure(EntityTypeBuilder<KycVerification> builder)
    {
        builder.ToTable("KycVerifications");

        builder.Property(k => k.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(k => k.FrontDocumentKey)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(k => k.BackDocumentKey)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(k => k.FullNameOnId)
            .HasMaxLength(200);

        builder.Property(k => k.RejectionReason)
            .HasMaxLength(500);

        builder.Property(k => k.SubmittedAt)
            .IsRequired();

        builder.HasIndex(k => k.UserId);
        builder.HasIndex(k => k.Status);

        // Restrict, matching ExternalMessage/PushNotificationOutbox - a
        // review decision is a record kept for audit purposes even if
        // the account is later anonymized (see
        // RequestAccountDeletionCommand, which itself checks nothing
        // KYC-related since a settled KYC status carries no ongoing
        // financial obligation).
        builder.HasOne(k => k.User)
            .WithMany()
            .HasForeignKey(k => k.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(k => k.ReviewedByUser)
            .WithMany()
            .HasForeignKey(k => k.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
