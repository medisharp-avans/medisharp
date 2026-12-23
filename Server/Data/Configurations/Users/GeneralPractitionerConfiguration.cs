using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Users
{
    public class GeneralPractitionerConfiguration : IEntityTypeConfiguration<GeneralPractitioner>
    {
        public void Configure(EntityTypeBuilder<GeneralPractitioner> builder)
        {
            builder.HasKey(g => g.Id);

            builder.HasIndex(g => g.UserId).IsUnique();

            builder.Property(g => g.AgbCode).HasMaxLength(8).IsFixedLength();
            builder.HasIndex(g => g.AgbCode).IsUnique();
            builder.Property(g => g.PracticeName).HasMaxLength(150);
            builder.Property(g => g.Email).HasMaxLength(254);

            builder.HasOne(g => g.User)
                .WithOne(u => u.GeneralPractitionerDetails)
                .HasForeignKey<GeneralPractitioner>(g => g.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}