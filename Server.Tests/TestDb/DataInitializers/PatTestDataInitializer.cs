using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Test data for end-to-end tests of PAT-01 (research results overview):
    /// builds on <see cref="BaseTestDataInitializer"/> and seeds:
    ///  - Patient A (Jan Jansen): 12 research results (with date, value, status, specialist and attachment)
    ///    to test details and pagination (> 10 items per page).
    ///  - Patient B (Piet Pietersen): distinct research results to verify strict patient isolation.
    ///  - Patient C (Anna de Boer): 0 research results to verify the empty dossier state.
    /// </summary>
    public class PatTestDataInitializer : BaseTestDataInitializer
    {
        public const string PatientAEmail = "jan.jansen@test.nl";
        public const string PatientBEmail = "piet.pietersen@test.nl";
        public const string PatientCEmail = "anna.deboer@test.nl";

        public const string PatientAPdfFileName = "bloeduitslag-jan-jansen.pdf";
        public const string PatientBUniqueMarker = "UNIEK-PAT-B-998877";

        private static readonly DateTime BaseReleasedAt =
            new(2026, 11, 1, 8, 30, 0, DateTimeKind.Utc);

        protected override async Task SeedExtraDataAsync(DbContext context, TestSeedData data)
        {
            var results = new List<ResearchResult>();

            // TC-PAT-01_1_1 & paginering: 12 uitslagen voor Patiënt A (Jan Jansen)
            var patientADefinitions =
                new (string Type, string Value, string Note, ResearchResultStatus Status, User EnteredBy)[]
                {
                    ("Bloedonderzoek", "HbA1c: 41 mmol/mol", "Binnen referentiewaarde bij controle.", ResearchResultStatus.Definitief, data.SpecialistUser1),
                    ("ECG", "Sinusritme, 67 bpm", "Geen afwijkingen op rust-ECG.", ResearchResultStatus.Definitief, data.SpecialistUser3),
                    ("Bloedonderzoek", "LDL-cholesterol: 2,2 mmol/L", "Goede waarde na leefstijladvies.", ResearchResultStatus.Definitief, data.SpecialistUser3),
                    ("Echocardiografie", "Normale ventrikelfunctie", "Geen klepafwijkingen gezien.", ResearchResultStatus.Definitief, data.SpecialistUser3),
                    ("Bloedonderzoek", "Hemoglobine: 8,8 mmol/L", "Normale waarde.", ResearchResultStatus.Definitief, data.SpecialistUser1),
                    ("Bloeddrukmeting", "Gemiddeld 122/76 mmHg", "Stabiele waarden over 24 uur.", ResearchResultStatus.Definitief, data.SpecialistUser3),
                    ("Bloedonderzoek", "TSH: 2,0 mIU/L", "Schildklierfunctie normaal.", ResearchResultStatus.Definitief, data.SpecialistUser2),
                    ("Audiometrie", "Lichte daling hoge tonen", "Besproken tijdens controle KNO.", ResearchResultStatus.Definitief, data.SpecialistUser1),
                    ("Bloedonderzoek", "Creatinine: 77 µmol/L", "Nierfunctie stabiel.", ResearchResultStatus.Definitief, data.SpecialistUser1),
                    ("Röntgenfoto thorax", "Geen acute afwijkingen", "Normaal thoraxbeeld.", ResearchResultStatus.Definitief, data.SpecialistUser3),
                    ("Bloedonderzoek", "Kalium: 4,2 mmol/L", "Binnen normale grenzen.", ResearchResultStatus.Definitief, data.SpecialistUser3),
                    ("Bloedonderzoek", "Ferritine: 19 µg/L", "Conceptuitslag in afwachting van terugkoppeling.", ResearchResultStatus.Concept, data.SpecialistUser2)
                };

            for (var i = 0; i < patientADefinitions.Length; i++)
            {
                var (type, value, note, status, enteredBy) = patientADefinitions[i];
                var releasedAt = BaseReleasedAt.AddHours(i * 6);

                var item = new ResearchResult
                {
                    Patient = data.Patient1,
                    EnteredBy = enteredBy,
                    Type = type,
                    Value = value,
                    Note = note,
                    Status = status,
                    ReleasedAt = releasedAt
                };

                if (i == 0)
                {
                    item.Attachments =
                    [
                        new Attachment
                        {
                            FileName = PatientAPdfFileName,
                            ContentType = "application/pdf",
                            StorageKey = "pat-01-uitslag-001",
                            SizeInBytes = 184320,
                            UploadedAt = releasedAt.AddMinutes(10),
                            UploadedBy = enteredBy
                        }
                    ];
                }

                results.Add(item);
            }

            // TC-PAT-01_2_1: herkenbare uitslag van Patiënt B (Piet Pietersen)
            results.Add(new ResearchResult
            {
                Patient = data.Patient2,
                EnteredBy = data.SpecialistUser2,
                Type = $"Huidonderzoek ({PatientBUniqueMarker})",
                Value = $"Uitslag {PatientBUniqueMarker}: rustig beeld",
                Note = $"Alleen voor Patiënt B — {PatientBUniqueMarker}",
                Status = ResearchResultStatus.Definitief,
                ReleasedAt = BaseReleasedAt.AddDays(3)
            });

            // TC-PAT-01_3_1: Patiënt C (Anna de Boer) krijgt bewust geen uitslagen

            context.Set<ResearchResult>().AddRange(results);
            await context.SaveChangesAsync();
        }
    }
}
