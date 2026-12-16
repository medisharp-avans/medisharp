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

            builder.Property(p => p.Medication).HasMaxLength(200).IsRequired();
            builder.Property(p => p.Dosage).HasMaxLength(200).IsRequired();
            builder.Property(p => p.PrescribedAt).IsRequired();

            builder.HasIndex(p => new { p.PatientId, p.PrescribedAt });
        }
    }
}
