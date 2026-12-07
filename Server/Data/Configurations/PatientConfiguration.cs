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

            builder.Property(p => p.PhoneNumber).IsRequired().HasMaxLength(20);
            builder.Property(p => p.Address).IsRequired().HasMaxLength(100);
            builder.Property(p => p.City).IsRequired().HasMaxLength(50);
            builder.Property(p => p.HasInsurance).HasDefaultValue(true);
            builder.Property(p => p.PolicyNumber).HasMaxLength(30); // same length as claims.policy_number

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

                // An insured patient must have a policy number (add this once existing patients are filled in).
                t.HasCheckConstraint(
                    "CK_Patients_PolicyNumber",
                    "[HasInsurance] = 0 OR ([PolicyNumber] IS NOT NULL AND LEN([PolicyNumber]) > 0)");
            });
        }
    }
}