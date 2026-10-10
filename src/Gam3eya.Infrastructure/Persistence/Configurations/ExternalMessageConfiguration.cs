using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gam3eya.Infrastructure.Persistence.Configurations;

public sealed class ExternalMessageConfiguration : IEntityTypeConfiguration<ExternalMessage>
{
    public void Configure(EntityTypeBuilder<ExternalMessage> builder)
    {
        builder.ToTable("ExternalMessages");

        builder.Property(m => m.Channel)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(m => m.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(m => m.PhoneNumber)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(m => m.Message)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(m => m.LastError)
            .HasMaxLength(500);

        builder.Property(m => m.AttemptCount)
            .IsRequired();

        builder.HasIndex(m => m.Status);
        builder.HasIndex(m => m.UserId);

        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
