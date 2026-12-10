using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories;
using Server.Services;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration;

[TestClass]
[TestCategory("Integration")]
public class ReferralSchedulingTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private AppointmentService CreateService()
    {
        var planningRepository = new PlanningRepository(DbContext);
        var calculateService = new CalculateService(new TreatmentCodeRepository(DbContext));
        var planningService = new PlanningService(planningRepository, calculateService);
        return new AppointmentService(new AppointmentRepository(DbContext), planningService,
            planningRepository, calculateService);
    }

    [TestMethod]
    public async Task ScheduleReferralAsync_PreferenceHasLaterSlot_BooksPreferredSpecialistOnOriginalReferral()
    {
        const int colleagueId = 1;
        const int preferredSpecialistId = 2;
        var firstWorkday = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam")).Date.AddDays(1);
        while (firstWorkday.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            firstWorkday = firstWorkday.AddDays(1);

        var earlierSlot = firstWorkday.AddHours(9);
        var preferredSlot = firstWorkday.AddHours(10);
        var referral = new Referral
        {
            PatientId = 2,
            GeneralPractitionerId = 1,
            Specialism = Specialism.KNO,
            PreferredSpecialistId = preferredSpecialistId,
            Reason = "Fictieve verwijzing voor een KNO-consult",
            TreatmentCode = "KNO002"
        };
        DbContext.Referrals.Add(referral);
        DbContext.Appointments.Add(new Appointment
        {
            PatientId = 1,
            SpecialistId = preferredSpecialistId,
            StartTime = earlierSlot,
            EndTime = preferredSlot,
            Status = AppointmentStatus.Ingepland
        });
        await DbContext.SaveChangesAsync();

        var planningRepository = new PlanningRepository(DbContext);
        Assert.IsFalse(await planningRepository.HasOverlapAsync(colleagueId, earlierSlot, preferredSlot));

        await CreateService().ScheduleReferralAsync(referral);

        var stored = await DbContext.Appointments.AsNoTracking().Include(appointment => appointment.Referral)
            .SingleAsync(appointment => appointment.ReferralId == referral.Id);
        Assert.AreEqual(preferredSpecialistId, stored.SpecialistId);
        Assert.AreEqual(preferredSlot, stored.StartTime);
        Assert.AreEqual(preferredSlot.AddHours(1), stored.EndTime);
        Assert.AreEqual(referral.PatientId, stored.PatientId);
        Assert.AreEqual(AppointmentStatus.Ingepland, stored.Status);
        Assert.IsTrue(stored.IsAutoScheduled);
        Assert.AreEqual("Ingepland", stored.Referral!.Status);
        Assert.AreEqual(1, await DbContext.Referrals.CountAsync(r => r.PatientId == referral.PatientId));
    }

    [TestMethod]
    public async Task CreateAutomaticAppointment_StoresAppointmentAsAutoScheduled()
    {
        var created = await CreateService().CreateAutomaticAppointment(new AppointmentAutomaticRequestDTO
        {
            PatientId = 2,
            Specialism = Specialism.KNO,
            Reason = "Fictieve verwijzing voor een KNO-consult",
            TreatmentCode = "KNO002"
        });

        var stored = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.Id == created.Id);
        Assert.IsTrue(stored.IsAutoScheduled);
    }
}
