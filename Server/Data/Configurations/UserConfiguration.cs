using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.HasKey(u => u.Id);

            builder.Property(u => u.FirstName).IsRequired().HasMaxLength(100);
            builder.Property(u => u.LastName).IsRequired().HasMaxLength(100);
            builder.Property(u => u.PasswordHash).IsRequired();
            builder.Property(u => u.Email).IsRequired().HasMaxLength(100);
            builder.Property(u => u.Role).IsRequired().HasConversion<string>();
            builder.Property(u => u.PasswordResetTokenHash).HasMaxLength(64);

            builder.Property(u => u.IsActive).HasDefaultValue(true);
            builder.Property(u => u.IsLockedOut).HasDefaultValue(false);

            builder.HasIndex(u => u.Email).IsUnique();

            builder.Ignore(u => u.FullName);
        }
    }
}