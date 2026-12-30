using System.Text;

namespace Server.Data.DevelopmentSeed;

// Research results and allergies of patients.
internal sealed partial class DevelopmentSeedBuilder
{
    private static readonly string[] ResearchTypes = ["Bloedonderzoek", "ECG", "Röntgenfoto thorax", "Urineonderzoek", "Longfunctie", "Oogdrukmeting"];
    private static readonly string[] ResearchValues = ["Hb 8,6 mmol/L", "Sinusritme 72/min", "Geen afwijkingen", "Leukocyten negatief", "FEV1 92%", "14 mmHg"];


    /// <summary>Research results on completed appointments.</summary>
    private void AddResearchResults()
    {
        var completed = _appointments.Where(a => a.Status == AppointmentStatus.Voltooid).ToList();
        var storageRoot = AttachmentStorageHelper.GetStorageRoot(configuration);
        Directory.CreateDirectory(storageRoot);

        // Research results: drafts, final but not released, and released to the patient.
        for (var i = 1; i < completed.Count; i += 5)
        {
            var appointment = completed[i];
            var status = i % 3 == 0 ? ResearchResultStatus.Concept : ResearchResultStatus.Definitief;
            var researchResult = new ResearchResult
            {
                Patient = appointment.Patient,
                EnteredBy = appointment.Specialist.User,
                Status = status,
                Type = Pick(ResearchTypes, i),
                Value = Pick(ResearchValues, i),
                Note = i % 2 == 0 ? "Zie ook de notitie bij de afspraak." : null,
                ReleasedAt = status == ResearchResultStatus.Definitief && i % 4 != 0 ? appointment.EndTime.AddDays(2) : null
            };

            if (i % 2 == 0)
            {
                var fileName = $"uitslag-{i}.pdf";
                var storageKey = $"seed/research-results/uitslag-{i}-{Guid.NewGuid():N}.pdf";
                var fullPath = AttachmentStorageHelper.TryResolveSafePath(configuration, storageKey)
                    ?? throw new InvalidOperationException($"Invalid seed attachment storage key '{storageKey}'.");

                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                var pdfBytes = CreateMinimalPdfBytes(
                    $"{researchResult.Type} - {researchResult.Value}",
                    $"Patient: {appointment.Patient.User?.Email ?? "onbekend"} | Status: {status}");
                File.WriteAllBytes(fullPath, pdfBytes);

                researchResult.Attachments =
                [
                    new Attachment
                    {
                        FileName = fileName,
                        ContentType = "application/pdf",
                        StorageKey = storageKey,
                        SizeInBytes = pdfBytes.Length,
                        UploadedAt = (researchResult.ReleasedAt ?? appointment.EndTime).AddMinutes(15),
                        UploadedBy = appointment.Specialist.User
                    }
                ];
            }

            db.ResearchResults.Add(researchResult);
        }
    }

    /// <summary>Allergies per patient.</summary>
    private void AddAllergies()
    {
        // 0 to 3 allergies per patient, added by the patient, the GP or a specialist.
        Allergen[] allergens = Enum.GetValues<Allergen>();
        for (var pi = 0; pi < _patients.Count; pi++)
        {
            var patient = _patients[pi];
            if (patient.IsEmergencyRegistration)
                continue;

            for (var k = 0; k < pi % 4; k++)
            {
                var addedBy = k == 0 && patient.User is not null ? patient.User : k == 1 ? patient.GeneralPractitioner!.User : _specialists[pi % _specialists.Count].User;
                db.Allergies.Add(new Allergy
                {
                    Patient = patient,
                    AddedBy = addedBy,
                    Description = allergens[(pi * 3 + k) % allergens.Length],
                    AddedAt = _now.AddDays(-10 * (k + 1) - pi)
                });
            }
        }
    }
}
