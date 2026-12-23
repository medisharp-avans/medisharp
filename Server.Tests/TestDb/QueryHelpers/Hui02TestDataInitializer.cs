using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb.DataInitializers.GeneralPractitionerPortal;

public class Hui02TestDataInitializer : PatTestDataInitializer
{
    public const string GeneralPractitionerAEmail = "visser@test.nl";
    public const string GeneralPractitionerBEmail = "huisarts.b@test.nl";
    public const string OtherGpPatientUniqueMarker = "UNIEK-HUI-B-998877";

    protected override async Task SeedExtraDataAsync(DbContext context, TestSeedData data)
    {
        await base.SeedExtraDataAsync(context, data);

        // Huisarts A (visser@test.nl) bestaat al en is via BaseTestDataInitializer gekoppeld aan Patient1
        var gpBUser = TestDbInitializer.CreateUser(
            "Dr.",
            "Bakker-Huisarts",
            GeneralPractitionerBEmail,
            UserRole.Huisarts);

        var gpB = new GeneralPractitioner
        {
            User = gpBUser
        };

        context.Set<User>().Add(gpBUser);
        context.Set<GeneralPractitioner>().Add(gpB);

        // Koppel Patient2 aan huisarts B zodat huisarts A uitslagen van Patient2 niet ziet
        data.Patient2.GeneralPractitioner = gpB;

        // Expliciete Concept-uitslag zonder vrijgavedatum voor Patient1 (zichtbaar voor huisarts A)
        context.Set<ResearchResult>().Add(new ResearchResult
        {
            Patient = data.Patient1,
            EnteredBy = data.SpecialistUser1,
            Type = "Conceptbloedonderzoek",
            Value = "In bewerking",
            Note = "Conceptuitslag zichtbaar voor huisarts vóór vrijgave.",
            Status = ResearchResultStatus.Concept,
            ReleasedAt = null
        });

        // Herkenbare uitslag bij Patient2 (van huisarts B)
        context.Set<ResearchResult>().Add(new ResearchResult
        {
            Patient = data.Patient2,
            EnteredBy = data.SpecialistUser2,
            Type = $"Controle ({OtherGpPatientUniqueMarker})",
            Value = $"Uitslag {OtherGpPatientUniqueMarker}",
            Note = $"Alleen voor patiënt van huisarts B — {OtherGpPatientUniqueMarker}",
            Status = ResearchResultStatus.Definitief,
            ReleasedAt = new DateTime(2026, 11, 5, 10, 0, 0, DateTimeKind.Utc)
        });

        await context.SaveChangesAsync();
    }
}
