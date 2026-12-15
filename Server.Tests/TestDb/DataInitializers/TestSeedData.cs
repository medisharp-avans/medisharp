
using Server.Models;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Contains the entities created by the shared test data initializer.
    /// These entities can be reused by individual test data initializers.
    /// </summary>
    public class TestSeedData
    {
        public required User PatientUser1 { get; init; }
        public required User PatientUser2 { get; init; }
        public required User PatientUser3 { get; init; }

        public required User GeneralPractitionerUser { get; init; }

        public required User SpecialistUser1 { get; init; }
        public required User SpecialistUser2 { get; init; }
        public required User SpecialistUser3 { get; init; }

        public required User EmployeeUser1 { get; init; }
        public required User EmployeeUser2 { get; init; }
        public required User AdminUser { get; init; }

        public required GeneralPractitioner GeneralPractitioner { get; init; }

        public required Specialist Specialist1 { get; init; }
        public required Specialist Specialist2 { get; init; }
        public required Specialist Specialist3 { get; init; }

        public required Patient Patient1 { get; init; }
        public required Patient Patient2 { get; init; }
        public required Patient Patient3 { get; init; }

        public required TreatmentCode CardiologyCode { get; init; }
        public required TreatmentCode DermatologyCode { get; init; }
        public required TreatmentCode KnoCode { get; init; }

        public required Referral Referral1 { get; init; }
        public required Referral Referral2 { get; init; }
    }
}
