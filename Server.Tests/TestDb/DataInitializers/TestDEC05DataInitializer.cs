using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Enums;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.TestDb
{
    /// <summary>
    /// Adds the test data required for the DEC-05 acceptance tests:
    /// one planned appointment today at 12:00 for Piet, with a referral for a treatment of 150 euro.
    /// </summary>
    public static class TestDEC05DataInitializer
    {
        public static async Task SeedAsync(DbContext context)
        {
            // Start with the existing DEC test data.
            await TestDECDataInitializer.SeedAsync(context);

            var patient = await context.Set<Patient>().SingleAsync(p => p.Bsn == "100000003");
            var gp = await context.Set<GeneralPractitioner>().SingleAsync();
            var specialist = await context.Set<Specialist>().SingleAsync();

            // Treatment used by the appointment that will be completed.
            var treatmentCode = new TreatmentCode
            {
                Code = "DEC05-001",
                Description = "Cardiologisch onderzoek",
                Specialism = Specialism.Cardiologie,
                DurationInQuarters = 4,
                Cost = 150m,
                IsActive = true
            };
            context.Set<TreatmentCode>().Add(treatmentCode);
            await context.SaveChangesAsync();

            var referral = new Referral
            {
                PatientId = patient.Id,
                GeneralPractitionerId = gp.Id,
                Specialism = Specialism.Cardiologie,
                PreferredSpecialistId = specialist.Id,
                Reason = "Controle voor DEC-05-test",
                Questionnaire = "Testvragenlijst",
                Urgency = ReferralUrgency.Regulier,
                TreatmentCode = treatmentCode.Code,
                Status = ReferralStatus.Ingepland,
                CreatedAt = DateTime.UtcNow
            };
            context.Set<Referral>().Add(referral);
            await context.SaveChangesAsync();

            // Create the appointment at 12:00 Dutch local time and convert it to UTC for storage.
            var dutchTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

            var dutchDate = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                dutchTimeZone).Date;

            var localStartTime = DateTime.SpecifyKind(
                dutchDate.AddHours(12),
                DateTimeKind.Unspecified);

            var startTime = TimeZoneInfo.ConvertTimeToUtc(
                localStartTime,
                dutchTimeZone);

            context.Set<Appointment>().Add(new Appointment
            {
                PatientId = patient.Id,
                SpecialistId = specialist.Id,
                ReferralId = referral.Id,
                TreatmentCode = referral.TreatmentCode,
                StartTime = startTime,
                EndTime = startTime.AddHours(1),
                Status = AppointmentStatus.Ingepland
            });

            await context.SaveChangesAsync();
        }
    }
}