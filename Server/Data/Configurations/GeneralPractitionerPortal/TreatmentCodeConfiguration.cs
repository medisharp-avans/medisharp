using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.SeedData;

namespace Server.Data.Configurations.GeneralPractitionerPortal
{
    public class TreatmentCodeConfiguration : IEntityTypeConfiguration<TreatmentCode>
    {
        public void Configure(EntityTypeBuilder<TreatmentCode> builder)
        {
            builder.HasKey(t => t.Code);
            builder.HasData(TreatmentSeedData.Read());

            builder.Property(t => t.Code).IsRequired().HasMaxLength(20);
            builder.Property(t => t.Description).IsRequired().HasMaxLength(250);
            builder.Property(t => t.Specialism).IsRequired().HasConversion<string>();
            builder.Property(t => t.DurationInQuarters).IsRequired();
            builder.Property(t => t.Cost).IsRequired().HasPrecision(10, 2);
            builder.Property(t => t.IsActive).IsRequired().HasDefaultValue(true);

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_TreatmentCodes_DurationInQuarters", "[DurationInQuarters] > 0");
                t.HasCheckConstraint("CK_TreatmentCodes_Cost", "[Cost] >= 0");
            });
        }
    }
}