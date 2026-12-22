using Microsoft.EntityFrameworkCore;
using Server.Data.Utils;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.PatientPortal
{
    /// <summary>Maps <see cref="Allergy"/> to the table allergies.</summary>
    public class AllergyConfiguration : IEntityTypeConfiguration<Allergy>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Allergy> builder)
        {
            builder.ToTable("allergies", t => t.HasCheckConstraint(
                "CK_allergies_description", DbEnum<Allergen>.CheckSql("description")));

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.PatientId).HasColumnName("patient_id");
            builder.Property(x => x.AddedById).HasColumnName("added_by_id");
            builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(150).HasConversion<string>();
            builder.Property(x => x.AddedAt).HasColumnName("added_at");

            builder.HasOne(x => x.Patient).WithMany(x => x.Allergies).HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.AddedBy).WithMany().HasForeignKey(x => x.AddedById).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
