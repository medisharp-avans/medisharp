using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations;

public class ReferralOptionConfiguration : IEntityTypeConfiguration<ReferralOption>
{
    public void Configure(EntityTypeBuilder<ReferralOption> e)
    {
        e.HasKey(option => new { option.Category, option.Name });
        e.Property(option => option.Category).HasMaxLength(20);
        e.Property(option => option.Name).HasMaxLength(100);
        e.HasData(
            new ReferralOption("Medication", "Amoxicilline"), new ReferralOption("Medication", "Ibuprofen"),
            new ReferralOption("Medication", "Metformine"), new ReferralOption("Medication", "Omeprazol"),
            new ReferralOption("Medication", "Paracetamol"), new ReferralOption("Allergy", "Amoxicilline"),
            new ReferralOption("Allergy", "Huisstofmijt"), new ReferralOption("Allergy", "Kippenei"),
            new ReferralOption("Allergy", "Koemelk"), new ReferralOption("Allergy", "Latex"),
            new ReferralOption("Allergy", "Pinda"), new ReferralOption("Allergy", "Sesamzaad"),
            new ReferralOption("Allergy", "Soja"));
    }
}
