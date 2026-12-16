using Microsoft.AspNetCore.Http;
using System.Net.Http.Json;
using System.Text;
using Server.Models.DTO.Requests;
using Server.Models.Enums;

namespace Server.Tests.TestDb.DataInitializers;

/// <summary>Synthetic patient and attachment data shared by the referral tests.</summary>
public static class Afs01ReferralTestData
{
    public const string Bsn = "000000000";
    public const string FirstName = "Sam";
    public const string LastName = "Dalen";
    public const string MedicalInformation = "RELEVANT-AFS-01a: fictieve bevinding";

    public static CreateReferralIntakeDTO Valid() => new()
    {
        Bsn = Bsn,
        PatientFirstName = FirstName,
        PatientNamePrefix = "van",
        PatientLastName = LastName,
        PatientPostalCode = "1234 AB",
        PatientHouseNumber = "12A",
        PatientPhoneNumber = "0000000000",
        PatientEmailAddress = "patient@example.test",
        Specialism = "KNO",
        TreatmentCode = "Z0005",
        ReasonForReferral = "Aanhoudende oorpijn. Wat is de oorzaak?",
        Medication = "Geen medicatie",
        MedicalInformation = MedicalInformation,
        Allergies = "Geen bekende allergieën",
        Urgency = ReferralUrgency.Regulier
    };

    public static byte[] FileBytes(string format) => format switch
    {
        "pdf" => Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF"),
        "png" => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jf2sAAAAASUVORK5CYII="),
        "jpg" or "jpeg" => [0xff, 0xd8, 0xff, 0xe0, 0xff, 0xd9],
        _ => Encoding.ASCII.GetBytes("Ongeldig testbestand")
    };

    public static MultipartFormDataContent Upload(string fileName, byte[] bytes, CreateReferralIntakeDTO? request = null)
    {
        var form = new MultipartFormDataContent();
        form.Add(JsonContent.Create(request ?? Valid()), "referral");
        form.Add(new ByteArrayContent(bytes), "attachments", fileName);
        return form;
    }
}
