using Server.Models.Enums;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models;

namespace Server.Tests.Fixtures
{
    public class ReferralRequests
    {
        public CreateReferralRequest Valid() => new()
        {
            Bsn = "000000000", // Synthetic; this phase tests presence, not the BSN checksum.
            PatientFirstName = "Sam",
            PatientNamePrefix = "van",
            PatientLastName = "Dalen",
            PatientPostalCode = "1234 AB",
            PatientHouseNumber = "12A",
            PatientPhoneNumber = "0000000000",
            PatientEmailAddress = "patient@example.test",
            Specialty = "KNO",
            TreatmentCode = "Z0005",
            ReasonForReferral = "Aanhoudende oorpijn",
            ClinicalQuestion = "Wat is de oorzaak?",
            Medication = "Geen",
            MedicalInformation = "Alleen geselecteerde relevante gegevens",
            Allergies = "Geen bekend",
            Urgency = ReferralUrgency.Regular
        };
    }
}
