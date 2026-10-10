using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public class ApplicationUserConfiguration 
    : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("Users");

        builder.Property(u => u.FirstName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(u => u.LastName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(u => u.CreatedAt)
            .IsRequired();

        builder.Property(u => u.LastLoginAt)
            .IsRequired(false);

        builder.Property(u => u.IsActive)
            .IsRequired();

        builder.Property(u => u.ExternalNotificationsEnabled)
            .IsRequired();

        builder.Property(u => u.SmsFallbackEnabled)
            .IsRequired();

        builder.Property(u => u.PhoneVerificationLastSentAt)
            .IsRequired(false);

        builder.Property(u => u.ProfilePictureUrl)
            .IsRequired(false)
            .HasMaxLength(500);

        builder.Property(u => u.DeletedAt)
            .IsRequired(false);

        builder.Property(u => u.KycStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        // Not unique (see AUDIT.md/CHANGELOG's "تفرّد رقم الهاتف" note -
        // nothing currently stops two accounts sharing a phone number) -
        // just an index. LoginCommandHandler.ResolveUserAsync added a
        // phone-number login path that queries this column on every such
        // login attempt; without this index that query is a full table
        // scan (AspNetUsers/Users has no built-in index on PhoneNumber the
        // way NormalizedEmail/NormalizedUserName get by default).
        builder.HasIndex(u => u.PhoneNumber);
    }
}
