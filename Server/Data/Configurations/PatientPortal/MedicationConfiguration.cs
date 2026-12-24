using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations.PatientPortal
{
    /// <summary>Maps <see cref="Medication"/> to the table medications.</summary>
    public class MedicationConfiguration : IEntityTypeConfiguration<Medication>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Medication> builder)
        {
            builder.ToTable("medications", table =>
            {
                table.HasCheckConstraint("CK_medications_form", DbEnum<MedicationForm>.CheckSql("form"));
            });

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
            builder.Property(x => x.Form).HasColumnName("form").HasMaxLength(50).HasConversion<string>();
            builder.Property(x => x.Strength).HasColumnName("strength").HasMaxLength(50).IsRequired();
            builder.Property(x => x.IsActive).HasColumnName("is_active");

            builder.HasIndex(x => new { x.Name, x.Form }).IsUnique();
            builder.HasData(
                new Medication { Id = 1, Name = "Amoxicilline", Form = MedicationForm.Capsule, Strength = "500 mg" },
                new Medication { Id = 2, Name = "Ibuprofen", Form = MedicationForm.Tablet, Strength = "400 mg" },
                new Medication { Id = 3, Name = "Metformine", Form = MedicationForm.Tablet, Strength = "500 mg" },
                new Medication { Id = 4, Name = "Omeprazol", Form = MedicationForm.Capsule, Strength = "20 mg" },
                new Medication { Id = 5, Name = "Paracetamol", Form = MedicationForm.Tablet, Strength = "500 mg" });
        }
    }
}
