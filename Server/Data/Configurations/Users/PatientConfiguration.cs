using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Users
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
            builder.Property(p => p.PhoneNumber).HasMaxLength(20).IsConcurrencyToken();
            builder.Property(p => p.FirstName).HasMaxLength(100).IsConcurrencyToken();
            builder.Property(p => p.NamePrefix).HasMaxLength(100).IsConcurrencyToken();
            builder.Property(p => p.LastName).HasMaxLength(100).IsConcurrencyToken();
            builder.Property(p => p.PostalCode).HasMaxLength(6).IsFixedLength().IsConcurrencyToken();
            builder.Property(p => p.HouseNumber).HasMaxLength(10).IsConcurrencyToken();
            builder.Property(p => p.Email).HasMaxLength(254).IsConcurrencyToken();
            builder.Property(p => p.EncryptedPolicyNumber).IsRequired(false).HasMaxLength(500);
            builder.Property(p => p.IsEmergencyRegistration).HasDefaultValue(false);
            builder.HasIndex(p => p.Email).IsUnique();
            builder.Ignore(p => p.HasInsurance);
            builder.Property(p => p.IsTemporaryPatient).IsRequired().HasDefaultValue(false);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Patients_UserId_Temporary",
                "[IsTemporaryPatient] = 1 OR ([UserId] IS NOT NULL AND NULLIF(LTRIM(RTRIM([Email])), N'') IS NOT NULL)"));

            builder.HasOne(p => p.User)
                .WithOne(u => u.PatientDetails)
                .HasForeignKey<Patient>(p => p.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(p => p.GeneralPractitioner)
                .WithMany(g => g.Patients)
                .HasForeignKey(p => p.GeneralPractitionerId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Patients_Bsn",
                    "LEN([Bsn]) = 9 AND [Bsn] NOT LIKE '%[^0-9]%'");
            });
        }
    }
}
