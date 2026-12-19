using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations
{
    public class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
    {
        public void Configure(EntityTypeBuilder<Prescription> builder)
        {
            builder.HasKey(p => p.Id);

            builder.HasOne(p => p.Patient)
                .WithMany(patient => patient.Prescriptions)
                .HasForeignKey(p => p.PatientId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(p => p.Specialist)
                .WithMany()
                .HasForeignKey(p => p.SpecialistId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(p => p.Medication).HasMaxLength(200).IsRequired();
            builder.Property(p => p.Dosage).HasMaxLength(100);
            builder.Property(p => p.Frequency).HasMaxLength(100).IsRequired();
            builder.Property(p => p.Instructions).HasMaxLength(1000);

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Prescriptions_NumberOfDoses", "[NumberOfDoses] > 0");
                t.HasCheckConstraint("CK_Prescriptions_EndDate", "[EndDate] IS NULL OR [EndDate] >= [StartDate]");
            });

            builder.HasIndex(p => new { p.PatientId, p.StartDate });
        }
    }
}
