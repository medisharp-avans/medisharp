using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Server.Repositories;
using Server.Services;
using Server.Utils;
using Server.Services.Interfaces.Claims;
using Server.Services.Interfaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.Appointments;

[TestClass]
[TestCategory("Integration")]
public class ReferralSchedulingTests : DatabaseTestBase
{
    private static readonly TimeZoneInfo DutchTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private AppointmentService CreateService(IAgendaService? agendaService = null)
    {
        var planningRepository = new PlanningRepository(DbContext);
        var calculateService = new CalculateService(new TreatmentCodeRepository(DbContext));
        var planningService = new PlanningService(planningRepository, calculateService,
            agendaService ?? Mock.Of<IAgendaService>(), Mock.Of<IAuditService>());
        return new AppointmentService(new AppointmentRepository(DbContext), planningService,
            planningRepository, calculateService, Mock.Of<IClaimService>(), Mock.Of<IAppointmentNotificationService>(),
            TestNotificationOptions.Create());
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
            StartTime = ConvertDateTimeTo.UtcTime(earlierSlot),
            EndTime = ConvertDateTimeTo.UtcTime(preferredSlot),
            Status = AppointmentStatus.Ingepland,
            TreatmentCode = "KNO002"
        });
        await DbContext.SaveChangesAsync();

        var planningRepository = new PlanningRepository(DbContext);
        Assert.IsFalse(await planningRepository.HasOverlapAsync(colleagueId, earlierSlot, preferredSlot));

        await CreateService().ScheduleReferralAsync(referral);

        var stored = await DbContext.Appointments.AsNoTracking().Include(appointment => appointment.Referral)
            .SingleAsync(appointment => appointment.ReferralId == referral.Id);
        Assert.AreEqual(preferredSpecialistId, stored.SpecialistId);
        Assert.AreEqual(preferredSlot, ConvertDateTimeTo.DutchTime(stored.StartTime));
        Assert.AreEqual(preferredSlot.AddHours(1), ConvertDateTimeTo.DutchTime(stored.EndTime));
        Assert.AreEqual(referral.PatientId, stored.PatientId);
        Assert.AreEqual(AppointmentStatus.Ingepland, stored.Status);
        Assert.IsTrue(stored.IsAutoScheduled);
        Assert.AreEqual(stored.Referral!.TreatmentCode, stored.TreatmentCode);
        Assert.AreEqual(ReferralStatus.Ingepland, stored.Referral!.Status);
        Assert.AreEqual(1, await DbContext.Referrals.CountAsync(r => r.PatientId == referral.PatientId));
    }

    [TestMethod]
    [TestCategory("TC-AFS-06_1_2")]
    public async Task ScheduleReferralAsync_PreferenceOnlyFreeAfterDeadline_BooksColleagueWithinTarget()
    {
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date;
        var colleagueStart = NextWorkday(today.AddDays(10)).AddHours(14);
        var preferredStart = NextWorkday(today.AddDays(28)).AddHours(11);
        var referral = NewKnoReferral(preferredSpecialistId: 1);
        DbContext.Referrals.Add(referral);
        DbContext.ExternalCalendarEvents.AddRange(
            CalendarBlock(1, "preferred-unavailable", today, preferredStart),
            CalendarBlock(2, "colleague-unavailable", today, colleagueStart));
        await DbContext.SaveChangesAsync();

        await CreateService().ScheduleReferralAsync(referral);

        var appointment = await DbContext.Appointments.AsNoTracking().Include(a => a.Referral)
            .SingleAsync(a => a.ReferralId == referral.Id);
        Assert.AreEqual(2, appointment.SpecialistId);
        Assert.AreEqual(colleagueStart, ConvertDateTimeTo.DutchTime(appointment.StartTime));
        Assert.AreEqual(AppointmentStatus.Ingepland, appointment.Status);
        Assert.AreEqual(ReferralStatus.Ingepland, appointment.Referral!.Status);

        var notices = await new AppointmentRepository(DbContext)
            .GetOverdueReferralAppointmentsAsync(new PagedQuery(), CancellationToken.None);
        Assert.IsEmpty(notices.Items);
    }

    [TestMethod]
    [TestCategory("TC-AFS-06_1_4")]
    public async Task ScheduleReferralAsync_TwoReferralsInitiallyChooseSameSlot_BooksDistinctSlots()
    {
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date;
        var firstSlot = NextWorkday(today.AddDays(1)).AddHours(10);
        var secondSlot = firstSlot.AddHours(1);
        var firstReferral = NewKnoReferral(preferredSpecialistId: 1, patientId: 1);
        var secondReferral = NewKnoReferral(preferredSpecialistId: 1, patientId: 2);
        DbContext.Referrals.AddRange(firstReferral, secondReferral);
        DbContext.ExternalCalendarEvents.AddRange(
            CalendarBlock(1, "before-free-slots", today, firstSlot),
            CalendarBlock(1, "after-free-slots", secondSlot.AddHours(1), today.AddDays(22)),
            CalendarBlock(2, "colleague-unavailable", today, today.AddDays(22)));
        await DbContext.SaveChangesAsync();

        var bothSelected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var selections = 0;
        async Task BookAsync(int referralId)
        {
            await using var context = TestDatabase.CreateDbContext();
            var planningRepository = new PlanningRepository(context);
            var calculator = new CalculateService(new TreatmentCodeRepository(context));
            var planner = new PlanningService(planningRepository, calculator,
                Mock.Of<IAgendaService>(), Mock.Of<IAuditService>());
            var synchronizedPlanner = new Mock<IPlanningService>();
            var firstSearch = true;
            synchronizedPlanner.Setup(p => p.FindSlotForReferralAsync(It.IsAny<Referral>(), It.IsAny<CancellationToken>()))
                .Returns(async (Referral candidate, CancellationToken token) =>
                {
                    var slot = await planner.FindSlotForReferralAsync(candidate, token);
                    if (firstSearch)
                    {
                        firstSearch = false;
                        // Force both requests to choose the same slot before either writes to SQL Server.
                        Assert.AreEqual(firstSlot, slot?.StartTime);
                        if (Interlocked.Increment(ref selections) == 2) bothSelected.SetResult();
                        await bothSelected.Task.WaitAsync(TimeSpan.FromSeconds(15), token);
                    }
                    return slot;
                });
            var service = new AppointmentService(new AppointmentRepository(context), synchronizedPlanner.Object,
                planningRepository, calculator, Mock.Of<IClaimService>(), Mock.Of<IAppointmentNotificationService>(),
                TestNotificationOptions.Create());
            var referral = await context.Referrals.SingleAsync(r => r.Id == referralId);
            Assert.IsNotNull(await service.ScheduleReferralAsync(referral));
        }

        await Task.WhenAll(BookAsync(firstReferral.Id), BookAsync(secondReferral.Id));

        var appointments = await DbContext.Appointments.AsNoTracking().Include(a => a.Referral)
            .Where(a => a.ReferralId == firstReferral.Id || a.ReferralId == secondReferral.Id)
            .OrderBy(a => a.StartTime).ToListAsync();
        Assert.HasCount(2, appointments);
        CollectionAssert.AreEqual(new[] { firstSlot, secondSlot }, appointments.Select(a => ConvertDateTimeTo.DutchTime(a.StartTime)).ToArray());
        CollectionAssert.AreEquivalent(new[] { firstReferral.Id, secondReferral.Id },
            appointments.Select(a => a.ReferralId!.Value).ToArray());
        Assert.IsTrue(appointments.All(a => a.SpecialistId == 1 && a.PatientId == a.Referral!.PatientId &&
            a.Referral.Status == ReferralStatus.Ingepland && a.Status == AppointmentStatus.Ingepland && a.IsAutoScheduled));
        Assert.IsTrue(appointments[0].EndTime <= appointments[1].StartTime);
    }

    [TestMethod]
    [TestCategory("TC-AFS-06_1_5")]
    public async Task ScheduleReferralAsync_ConnectedCalendarBlocksFirstSlot_BooksAfterImportedEvent()
    {
        var tomorrow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date.AddDays(1);
        var workStart = NextWorkday(tomorrow).AddHours(9);
        var expectedStart = workStart.AddMinutes(90);
        const int preferredSpecialistId = 1;
        using var feed = new TestIcsServer();
        var url = feed.AddCalendar(workStart, expectedStart - workStart);

        await using var api = await ReferralTestApi.StartAsync();
        var specialistUserId = await DbContext.Specialists.Where(s => s.Id == preferredSpecialistId)
            .Select(s => s.UserId).SingleAsync();
        using var specialist = api.CreateClient(UserRole.Specialist, specialistUserId);
        using var response = await specialist.PostAsJsonAsync("/api/calendar/connect", new { icalUrl = url });
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var blocker = await DbContext.ExternalCalendarEvents.AsNoTracking()
            .SingleAsync(e => e.SpecialistId == preferredSpecialistId);
        Assert.AreEqual(TimeZoneInfo.ConvertTimeToUtc(workStart, DutchTimeZone), blocker.StartUtc);
        Assert.AreEqual(TimeZoneInfo.ConvertTimeToUtc(expectedStart, DutchTimeZone), blocker.EndUtc);

        var referral = NewKnoReferral(preferredSpecialistId: preferredSpecialistId);
        referral.TreatmentCode = "Z0005"; // Consult oren, 45 minuten.
        DbContext.Referrals.Add(referral);
        await DbContext.SaveChangesAsync();
        await CreateService(Mock.Of<IAgendaService>(MockBehavior.Strict)).ScheduleReferralAsync(referral);

        var appointment = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.ReferralId == referral.Id);
        Assert.AreEqual(preferredSpecialistId, appointment.SpecialistId);
        Assert.AreEqual(expectedStart, ConvertDateTimeTo.DutchTime(appointment.StartTime));
        Assert.AreEqual(expectedStart.AddMinutes(45), ConvertDateTimeTo.DutchTime(appointment.EndTime));
        Assert.AreEqual(AppointmentStatus.Ingepland, appointment.Status);
    }

    [TestMethod]
    [TestCategory("TC-AFS-06_2_2")]
    [DataRow(0, false, DisplayName = "Precies op de grens van 21 dagen")]
    [DataRow(15, true, DisplayName = "15 minuten voorbij de grens op dag 21")]
    [DataRow(1440, true, DisplayName = "Dag 22 op hetzelfde tijdstip")]
    public async Task ScheduleReferralAsync_AtOrAfterDeadline_BooksFirstSlotWithCorrectNotice(int minutesAfterDeadline,
        bool expectedNotice)
    {
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date;
        var receiptDate = today.AddDays(-1);
        while (receiptDate.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday)
            receiptDate = receiptDate.AddDays(-1);

        var receivedAt = receiptDate.AddHours(10);
        var firstFreeSlot = receivedAt.AddDays(21).AddMinutes(minutesAfterDeadline);
        var referral = NewKnoReferral();
        referral.CreatedAt = TimeZoneInfo.ConvertTimeToUtc(receivedAt, DutchTimeZone);
        DbContext.Referrals.Add(referral);
        DbContext.ExternalCalendarEvents.AddRange(
            CalendarBlock(1, "specialist-unavailable", today, firstFreeSlot),
            CalendarBlock(2, "colleague-unavailable", today, firstFreeSlot.AddHours(1)));
        await DbContext.SaveChangesAsync();

        await CreateService().ScheduleReferralAsync(referral);

        var appointment = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.ReferralId == referral.Id);
        Assert.AreEqual(firstFreeSlot, ConvertDateTimeTo.DutchTime(appointment.StartTime));
        Assert.AreEqual(AppointmentStatus.Ingepland, appointment.Status);
        Assert.AreEqual(ReferralStatus.Ingepland, referral.Status);
        await using var api = await ReferralTestApi.StartAsync();
        using var administration = api.CreateClient(UserRole.Ziekenhuismedewerker);
        var notices = await administration.GetFromJsonAsync<PagedResult<OverdueReferralAppointmentDTO>>(
            "/api/appointments/overdue-referrals");
        Assert.AreEqual(expectedNotice, notices!.Items.Any(item => item.ReferralId == referral.Id));
    }

    private static DateTime NextWorkday(DateTime date)
    {
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            date = date.AddDays(1);
        return date;
    }

    private static Referral NewKnoReferral(int? preferredSpecialistId = null, int patientId = 2) => new()
    {
        PatientId = patientId,
        GeneralPractitionerId = 1,
        Specialism = Specialism.KNO,
        PreferredSpecialistId = preferredSpecialistId,
        TreatmentCode = "KNO002",
        Reason = "Fictieve verwijzing voor een KNO-consult"
    };

    private static ExternalCalendarEvent CalendarBlock(int specialistId, string uid, DateTime from, DateTime until) => new()
    {
        SpecialistId = specialistId,
        ExternalUid = uid,
        Title = "Fictieve blokkade",
        StartUtc = TimeZoneInfo.ConvertTimeToUtc(from, DutchTimeZone),
        EndUtc = TimeZoneInfo.ConvertTimeToUtc(until, DutchTimeZone)
    };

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
        Assert.AreEqual(earliestSlot, ConvertDateTimeTo.DutchTime(stored.StartTime));
        Assert.AreEqual(earliestSlot.AddHours(1), ConvertDateTimeTo.DutchTime(stored.EndTime));
        Assert.AreEqual(AppointmentStatus.Ingepland, stored.Status);
        Assert.IsTrue(stored.IsAutoScheduled);
        Assert.AreEqual(ReferralStatus.Ingepland, stored.Referral!.Status);

        var overdue = await new AppointmentRepository(DbContext)
            .GetOverdueReferralAppointmentsAsync(new PagedQuery(), CancellationToken.None);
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
            StartTime = ConvertDateTimeTo.UtcTime(start),
            EndTime = ConvertDateTimeTo.UtcTime(start.AddHours(1)),
            IsAutoScheduled = automatic,
            TreatmentCode = "KNO002",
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
        patientWithoutAccount.IsTemporaryPatient = true;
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
        var page = await administration.GetFromJsonAsync<PagedResult<OverdueReferralAppointmentDTO>>(
            "/api/appointments/overdue-referrals");
        Assert.HasCount(2, page!.Items);
        Assert.AreEqual(late.ReferralId, page.Items[0].ReferralId);
        Assert.AreEqual(ConvertDateTimeTo.DutchTime(late.StartTime), page.Items[0].StartTime);
        Assert.AreEqual(Specialism.KNO, page.Items[0].Specialism);
        Assert.AreEqual("Piet Pietersen", page.Items[0].PatientName);
        Assert.AreEqual(later.ReferralId, page.Items[1].ReferralId);
        Assert.AreEqual("Anna de Boer", page.Items[1].PatientName);
        Assert.AreEqual(page.Items.Count, page.TotalCount);
        Assert.AreEqual(1, page.TotalPages);

        var secondPage = await administration.GetFromJsonAsync<PagedResult<OverdueReferralAppointmentDTO>>(
            "/api/appointments/overdue-referrals?page=2&pageSize=1");
        Assert.AreEqual(2, secondPage!.Page);
        Assert.AreEqual(2, secondPage.TotalPages);
        Assert.AreEqual(later.ReferralId, secondPage.Items.Single().ReferralId);

        await using var apiWithoutPlanning = await ReferralTestApi.StartAsync(autoSchedulingEnabled: false);
        using var staffWithoutPlanning = apiWithoutPlanning.CreateClient(UserRole.Ziekenhuismedewerker);
        using var disabledResponse = await staffWithoutPlanning.GetAsync("/api/appointments/overdue-referrals");
        Assert.AreEqual(HttpStatusCode.NotFound, disabledResponse.StatusCode);

        var overview = await new AppointmentRepository(DbContext)
            .GetOverviewAsync(null, null, deadline.Date, deadline.Date.AddDays(3));
        Assert.AreEqual("Piet Pietersen", overview.Single(row => row.Id == late.Id).PatientName);
        Assert.AreEqual("Anna de Boer", overview.Single(row => row.Id == later.Id).PatientName);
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
        agenda.Setup(service => service.SyncConfirmedRangeAsync(It.Is<Specialist>(s => s.Id == specialistId),
                cachedUntil, It.Is<DateTime>(to => to > earliestUtcSlot), CancellationToken.None))
            .Returns(async () =>
            {
                if (!confirmsPeriod) return false;

                DbContext.ExternalCalendarEvents.Add(new ExternalCalendarEvent
                {
                    SpecialistId = specialistId,
                    ExternalUid = "extended-calendar-block",
                    Title = "Fictieve blokkade uit de extra synchronisatie",
                    StartUtc = earliestUtcSlot,
                    EndUtc = earliestUtcSlot.AddHours(1)
                });
                await DbContext.SaveChangesAsync();
                return true;
            });

        var result = await CreateService(agenda.Object).ScheduleReferralAsync(referral);

        agenda.Verify(service => service.SyncConfirmedRangeAsync(It.Is<Specialist>(s => s.Id == specialistId),
            cachedUntil, It.Is<DateTime>(to => to > earliestUtcSlot), CancellationToken.None), Times.Once);
        var stored = await DbContext.Referrals.AsNoTracking().Include(r => r.Appointment)
            .SingleAsync(r => r.Id == referral.Id);
        if (confirmsPeriod)
        {
            Assert.IsNotNull(result);
            Assert.AreEqual(ReferralStatus.Ingepland, stored.Status);
            Assert.AreEqual(earliestLocalSlot.AddHours(1), ConvertDateTimeTo.DutchTime(stored.Appointment!.StartTime));
            Assert.IsNull(stored.SchedulingIssue);
            return;
        }

        Assert.IsNull(result);
        Assert.IsNull(stored.Appointment);
        Assert.AreEqual(ReferralStatus.Open, stored.Status);
        Assert.AreEqual("ExternalCalendarUnavailable", stored.SchedulingIssue);

        await using var api = await ReferralTestApi.StartAsync();
        using var administration = api.CreateClient(UserRole.Ziekenhuismedewerker);
        using var gp = api.CreateClient(UserRole.Huisarts);
        var administrationRows = await administration.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>("/api/referrals/open");
        var gpRows = await gp.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>("/api/referrals/open");
        Assert.AreEqual("ExternalCalendarUnavailable",
            administrationRows!.Items.Single(r => r.Id == referral.Id).SchedulingIssue);
        Assert.IsNull(gpRows!.Items.Single(r => r.Id == referral.Id).SchedulingIssue);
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
}
