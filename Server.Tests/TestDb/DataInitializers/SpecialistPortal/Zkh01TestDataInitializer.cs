using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.PatientPortal;

namespace Server.Tests.TestDb.DataInitializers.SpecialistPortal
{
    /// <summary>
    /// Basisdata plus onderzoeksresultaten (Concept en Definitief) en bijlagen
    /// voor ZKH-01 E2E-testen.
    /// </summary>
    public class Zkh01TestDataInitializer : BaseTestDataInitializer
    {
        public const string Specialist1Email = "devries@test.nl";
        public const string Specialist2Email = "bakker@test.nl";
        public const string Patient1Name = "Jan Jansen";
        public const string Patient2Name = "Piet Pietersen";
        public const string Patient3Name = "Anna de Boer";

        public const string DraftTypeForEdit = "Bloedonderzoek concept";
        public const string FinalTypeForLock = "ECG definitief";
        public const string Patient2Type = "KNO-meting Piet";

        protected override async Task SeedExtraDataAsync(DbContext context, TestSeedData data)
        {
            var db = (AppDbContext)context;
            var now = DateTime.UtcNow;

            var draftResult = new ResearchResult
            {
                PatientId = data.Patient1.Id,
                EnteredById = data.SpecialistUser1.Id,
                Type = DraftTypeForEdit,
                Value = "Hb: 8.8 mmol/L",
                Note = "Initiële conceptnotitie voor patiënt 1",
                Status = ResearchResultStatus.Concept,
                ReleasedAt = null
            };

            var finalResult = new ResearchResult
            {
                PatientId = data.Patient1.Id,
                EnteredById = data.SpecialistUser1.Id,
                Type = FinalTypeForLock,
                Value = "72 bpm, sinusritme",
                Note = "Definitief vastgelegd resultaat",
                Status = ResearchResultStatus.Definitief,
                ReleasedAt = now.AddHours(-4)
            };

            var patient2Result = new ResearchResult
            {
                PatientId = data.Patient2.Id,
                EnteredById = data.SpecialistUser1.Id,
                Type = Patient2Type,
                Value = "Gehoorgrens normaal",
                Note = "Alleen bij patiënt 2 zichtbaar",
                Status = ResearchResultStatus.Concept,
                ReleasedAt = null
            };

            db.Set<ResearchResult>().AddRange(draftResult, finalResult, patient2Result);
            await db.SaveChangesAsync();

            var draftAttachment = new Attachment
            {
                Id = Guid.NewGuid(),
                ResearchResultId = draftResult.Id,
                UploadedById = data.SpecialistUser1.Id,
                FileName = "bestaande-uitslag.pdf",
                ContentType = "application/pdf",
                StorageKey = $"zkh01-seed/{Guid.NewGuid()}.pdf",
                SizeInBytes = 2048,
                UploadedAt = now.AddHours(-2)
            };

            var patient2Attachment = new Attachment
            {
                Id = Guid.NewGuid(),
                ResearchResultId = patient2Result.Id,
                UploadedById = data.SpecialistUser1.Id,
                FileName = "patient2-meting.png",
                ContentType = "image/png",
                StorageKey = $"zkh01-seed/{Guid.NewGuid()}.png",
                SizeInBytes = 4096,
                UploadedAt = now.AddHours(-1)
            };

            db.Set<Attachment>().AddRange(draftAttachment, patient2Attachment);
            await db.SaveChangesAsync();
        }
    }
}