using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations
{
    public class PatientConfiguration : IEntityTypeConfiguration<Patient>
    {
        public void Configure(EntityTypeBuilder<Patient> builder)
        {
            builder.HasKey(p => p.Id);

            builder.HasIndex(p => p.Bsn).IsUnique();

            builder.Property(p => p.Bsn)
                .IsRequired()
                .HasMaxLength(9);

            builder.HasIndex(p => p.LastName);
            builder.Property(p => p.PhoneNumber).HasMaxLength(32).IsConcurrencyToken();
            builder.Property(p => p.FirstName).HasMaxLength(200).IsConcurrencyToken();
            builder.Property(p => p.NamePrefix).HasMaxLength(200).IsConcurrencyToken();
            builder.Property(p => p.LastName).HasMaxLength(200).IsConcurrencyToken();
            builder.Property(p => p.PostalCode).HasMaxLength(12).IsConcurrencyToken();
            builder.Property(p => p.HouseNumber).HasMaxLength(20).IsConcurrencyToken();
            builder.Property(p => p.Email).HasMaxLength(254).IsConcurrencyToken();
            builder.Property(p => p.Address).IsRequired().HasMaxLength(100);
            builder.Property(p => p.City).IsRequired().HasMaxLength(50);
            builder.Property(p => p.HasInsurance).HasDefaultValue(true);
            builder.Property(p => p.IsTemporaryPatient).IsRequired().HasDefaultValue(false);

            // A linked account already has a required email on Users. The contact email on Patients is optional.
            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Patients_UserId_Temporary",
                "[IsTemporaryPatient] = 1 OR [UserId] IS NOT NULL"));

            builder.HasOne(p => p.User)
                .WithOne(u => u.PatientDetails)
                .HasForeignKey<Patient>(p => p.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(p => p.GeneralPractitioner)
                .WithMany(g => g.Patients)
                .HasForeignKey(p => p.GeneralPractitionerId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Patients_Bsn",
                "LEN([Bsn]) = 9 AND [Bsn] NOT LIKE '%[^0-9]%'"));
        }
    }
}
