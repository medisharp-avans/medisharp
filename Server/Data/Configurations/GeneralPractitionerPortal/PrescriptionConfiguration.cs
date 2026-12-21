using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.GeneralPractitionerPortal
{
    /// <summary>Maps <see cref="Prescription"/> to the table prescriptions.</summary>
    public class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Prescription> builder)
        {
            builder.ToTable("prescriptions");

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.PatientId).HasColumnName("patient_id");
            builder.Property(x => x.SpecialistId).HasColumnName("specialist_id");
            builder.Property(x => x.MedicationId).HasColumnName("medication_id");
            builder.Property(x => x.Dosage).HasColumnName("dosage").HasMaxLength(100);
            builder.Property(x => x.Frequency).HasColumnName("frequency").HasMaxLength(100).IsRequired();
            builder.Property(x => x.NumberOfDoses).HasColumnName("number_of_doses");
            builder.Property(x => x.StartDate).HasColumnName("start_date");
            builder.Property(x => x.EndDate).HasColumnName("end_date");
            builder.Property(x => x.Instructions).HasColumnName("instructions").HasMaxLength(500);
            builder.Property(x => x.CreatedAt).HasColumnName("created_at");

            builder.HasOne(x => x.Patient).WithMany(x => x.Prescriptions).HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Specialist).WithMany().HasForeignKey(x => x.SpecialistId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Medication).WithMany().HasForeignKey(x => x.MedicationId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
