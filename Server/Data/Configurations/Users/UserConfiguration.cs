using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Users
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.HasKey(u => u.Id);

            builder.Property(u => u.FirstName).IsRequired().HasMaxLength(100);
            builder.Property(u => u.LastName).IsRequired().HasMaxLength(100);
            builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(256);
            builder.Property(u => u.Email).IsRequired().HasMaxLength(254);
            builder.Property(u => u.NamePrefix).HasMaxLength(100);
            builder.Property(u => u.PhoneNumber).HasMaxLength(20);
            builder.Property(u => u.Role).IsRequired().HasConversion<string>();
            builder.Property(u => u.PasswordResetTokenHash).HasMaxLength(64);

            builder.Property(u => u.IsLockedOut).HasDefaultValue(false);

            builder.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            builder.HasIndex(u => u.Email).IsUnique();

            builder.Ignore(u => u.FullName);
            builder.Ignore(u => u.IsActive);
        }
    }
}