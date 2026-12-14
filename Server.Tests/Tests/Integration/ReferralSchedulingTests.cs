using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories;
using Server.Services;
using Server.Services.InterFaces;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration;

[TestClass]
[TestCategory("Integration")]
public class ReferralSchedulingTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private AppointmentService CreateService(IAgendaService? agendaService = null)
    {
        var planningRepository = new PlanningRepository(DbContext);
        var calculateService = new CalculateService(new TreatmentCodeRepository(DbContext));
        var planningService = new PlanningService(planningRepository, calculateService,
            agendaService ?? Mock.Of<IAgendaService>(), Mock.Of<IAuditService>());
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
    [DataRow(28)]
    [DataRow(91)]
    public async Task ScheduleReferralAsync_NoSlotWithinThreeWeeks_BooksEarliestLaterSlotAcrossSpecialists(
        int daysUntilFirstSlot)
    {
        const int preferredSpecialistId = 1;
        const int colleagueId = 2;
        var dutchTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
        var receivedAt = DateTime.UtcNow;
        var receivedDate = TimeZoneInfo.ConvertTimeFromUtc(receivedAt, dutchTimeZone).Date;
        var earliestSlot = receivedDate.AddDays(daysUntilFirstSlot).AddHours(9);
        while (earliestSlot.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            earliestSlot = earliestSlot.AddDays(1);

        var referral = new Referral
        {
            PatientId = 2,
            GeneralPractitionerId = 1,
            Specialism = Specialism.KNO,
            PreferredSpecialistId = preferredSpecialistId,
            Reason = "Fictieve verwijzing voor een KNO-consult",
            TreatmentCode = "KNO002",
            CreatedAt = receivedAt
        };
        DbContext.Referrals.Add(referral);
        DbContext.ExternalCalendarEvents.AddRange(
            new ExternalCalendarEvent
            {
                SpecialistId = preferredSpecialistId,
                ExternalUid = "preferred-specialist-busy",
                Title = "Fictieve blokkade",
                StartUtc = TimeZoneInfo.ConvertTimeToUtc(receivedDate, dutchTimeZone),
                EndUtc = TimeZoneInfo.ConvertTimeToUtc(earliestSlot.AddHours(1), dutchTimeZone)
            },
            new ExternalCalendarEvent
            {
                SpecialistId = colleagueId,
                ExternalUid = "colleague-busy",
                Title = "Fictieve blokkade",
                StartUtc = TimeZoneInfo.ConvertTimeToUtc(receivedDate, dutchTimeZone),
                EndUtc = TimeZoneInfo.ConvertTimeToUtc(earliestSlot, dutchTimeZone)
            });
        await DbContext.SaveChangesAsync();

        await CreateService().ScheduleReferralAsync(referral);

        var stored = await DbContext.Appointments.AsNoTracking().Include(appointment => appointment.Referral)
            .SingleOrDefaultAsync(appointment => appointment.ReferralId == referral.Id);
        Assert.IsNotNull(stored, "De verwijzing moet ook na drie weken ingepland worden.");
        Assert.AreEqual(colleagueId, stored.SpecialistId);
        Assert.AreEqual(earliestSlot, stored.StartTime);
        Assert.AreEqual(earliestSlot.AddHours(1), stored.EndTime);
        Assert.AreEqual(AppointmentStatus.Ingepland, stored.Status);
        Assert.IsTrue(stored.IsAutoScheduled);
        Assert.AreEqual("Ingepland", stored.Referral!.Status);

        var overdue = await new AppointmentRepository(DbContext)
            .GetOverdueReferralAppointmentsAsync(1, CancellationToken.None);
        Assert.AreEqual(referral.Id, overdue.Items.Single().ReferralId);
    }

    [TestMethod]
    public async Task OverdueReferrals_AdministrationSeesOnlyLateActiveAutomaticAppointments()
    {
        var receivedAt = new DateTime(2027, 3, 11, 9, 0, 0, DateTimeKind.Utc);
        // The clocks change during the three weeks. 09:00 UTC on receipt was 10:00 Dutch time.
        var deadline = new DateTime(2027, 4, 1, 10, 0, 0);
        Appointment AppointmentAt(DateTime start, bool automatic, AppointmentStatus status, int patientId = 2) => new()
        {
            PatientId = patientId,
            SpecialistId = 1,
            StartTime = start,
            EndTime = start.AddHours(1),
            IsAutoScheduled = automatic,
            Status = status,
            Referral = new Referral
            {
                PatientId = patientId,
                GeneralPractitionerId = 1,
                Specialism = Specialism.KNO,
                Reason = "Fictieve verwijzing voor een KNO-consult",
                TreatmentCode = "KNO002",
                CreatedAt = receivedAt
            }
        };

        var patientWithoutAccount = await DbContext.Patients.SingleAsync(patient => patient.Id == 3);
        patientWithoutAccount.UserId = null;
        patientWithoutAccount.FirstName = "Anna";
        patientWithoutAccount.NamePrefix = "de";
        patientWithoutAccount.LastName = "Boer";

        var late = AppointmentAt(deadline.AddMinutes(15), true, AppointmentStatus.Ingepland);
        var later = AppointmentAt(deadline.AddDays(1), true, AppointmentStatus.Ingepland, patientWithoutAccount.Id);
        DbContext.Appointments.AddRange(
            later,
            AppointmentAt(deadline, true, AppointmentStatus.Ingepland),
            late,
            AppointmentAt(deadline.AddDays(1).AddHours(1), false, AppointmentStatus.Ingepland),
            AppointmentAt(deadline.AddDays(2), true, AppointmentStatus.Geannuleerd));
        await DbContext.SaveChangesAsync();

        await using var api = await ReferralTestApi.StartAsync();
        using var administration = api.CreateClient(UserRole.Ziekenhuismedewerker);
        var page = await administration.GetFromJsonAsync<OverdueReferralAppointmentsPageDTO>(
            "/api/appointments/overdue-referrals");
        Assert.HasCount(2, page!.Items);
        Assert.AreEqual(late.ReferralId, page.Items[0].ReferralId);
        Assert.AreEqual(late.StartTime, page.Items[0].StartTime);
        Assert.AreEqual(Specialism.KNO, page.Items[0].Specialism);
        Assert.AreEqual("Piet Pietersen", page.Items[0].PatientName);
        Assert.AreEqual(later.ReferralId, page.Items[1].ReferralId);
        Assert.AreEqual("Anna de Boer", page.Items[1].PatientName);
        Assert.IsFalse(page.HasNextPage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ScheduleReferralAsync_OutsideCalendarCache_RequiresConfirmedAvailability(bool confirmsPeriod)
    {
        const int specialistId = 3;
        var dutchTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
        var now = DateTime.UtcNow;
        var cachedUntil = now.Date.AddMonths(6);
        var earliestLocalSlot = TimeZoneInfo.ConvertTimeFromUtc(cachedUntil, dutchTimeZone).Date.AddDays(1).AddHours(9);
        while (earliestLocalSlot.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            earliestLocalSlot = earliestLocalSlot.AddDays(1);

        var earliestUtcSlot = TimeZoneInfo.ConvertTimeToUtc(earliestLocalSlot, dutchTimeZone);
        var specialist = await DbContext.Specialists.SingleAsync(s => s.Id == specialistId);
        specialist.EncryptedIcalUrl = "fictieve-koppeling";
        specialist.LastSyncedUtc = now;
        DbContext.ExternalCalendarEvents.Add(new ExternalCalendarEvent
        {
            SpecialistId = specialistId,
            ExternalUid = "stored-calendar-block",
            Title = "Fictieve blokkade",
            StartUtc = now.AddDays(-1),
            EndUtc = earliestUtcSlot
        });
        var referral = new Referral
        {
            PatientId = 2,
            GeneralPractitionerId = 1,
            Specialism = Specialism.Cardiologie,
            Reason = "Fictieve verwijzing voor een cardiologieconsult",
            TreatmentCode = "ABC123",
            CreatedAt = now
        };
        DbContext.Referrals.Add(referral);
        await DbContext.SaveChangesAsync();

        var agenda = new Mock<IAgendaService>();
        agenda.Setup(service => service.GetConfirmedBusyIntervalsAsync(It.Is<Specialist>(s => s.Id == specialistId),
                cachedUntil, It.Is<DateTime>(to => to > earliestUtcSlot), CancellationToken.None))
            .ReturnsAsync(confirmsPeriod
                ? new[] { (earliestUtcSlot, earliestUtcSlot.AddHours(1)) }
                : null);

        var result = await CreateService(agenda.Object).ScheduleReferralAsync(referral);

        agenda.Verify(service => service.GetConfirmedBusyIntervalsAsync(It.Is<Specialist>(s => s.Id == specialistId),
            cachedUntil, It.Is<DateTime>(to => to > earliestUtcSlot), CancellationToken.None), Times.Once);
        var stored = await DbContext.Referrals.AsNoTracking().Include(r => r.Appointment)
            .SingleAsync(r => r.Id == referral.Id);
        if (confirmsPeriod)
        {
            Assert.IsNotNull(result);
            Assert.AreEqual("Ingepland", stored.Status);
            Assert.AreEqual(earliestLocalSlot.AddHours(1), stored.Appointment!.StartTime);
            Assert.IsNull(stored.SchedulingIssue);
            return;
        }

        Assert.IsNull(result);
        Assert.IsNull(stored.Appointment);
        Assert.AreEqual("Open", stored.Status);
        Assert.AreEqual(ReferralSchedulingIssue.ExternalCalendarUnavailable, stored.SchedulingIssue);

        await using var api = await ReferralTestApi.StartAsync();
        using var administration = api.CreateClient(UserRole.Ziekenhuismedewerker);
        using var gp = api.CreateClient(UserRole.Huisarts);
        var administrationRows = await administration.GetFromJsonAsync<ReferralListItemDTO[]>("/api/referrals/open");
        var gpRows = await gp.GetFromJsonAsync<ReferralListItemDTO[]>("/api/referrals/open");
        Assert.AreEqual(nameof(ReferralSchedulingIssue.ExternalCalendarUnavailable),
            administrationRows!.Single(r => r.Id == referral.Id).SchedulingIssue);
        Assert.IsNull(gpRows!.Single(r => r.Id == referral.Id).SchedulingIssue);
    }

    [TestMethod]
    [DataRow(UserRole.Patient)]
    [DataRow(UserRole.Huisarts)]
    [DataRow(UserRole.Specialist)]
    public async Task OverdueReferrals_OtherRolesCannotReadNotices(UserRole role)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var client = api.CreateClient(role);
        using var response = await client.GetAsync("/api/appointments/overdue-referrals");

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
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
