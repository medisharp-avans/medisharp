using Microsoft.EntityFrameworkCore;
using Server.Models.Enums;
using Server.Tests.PageModels;
using Server.Tests.PageModels.Appointments;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.EndToEnd.Appointments
{
    [TestClass]
    public class ZKH_03_Tests : EndToEndTestBase
    {
        private const string DeVries = "Dr. De Vries";   // the specialist who is logged in
        private const string DeVriesEmail = "devries@test.nl";
        private const string Bakker = "Dr. Bakker";      // another specialist, must never be visible
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string Anna = "Anna de Boer";

        private const string Planned = "Ingepland";
        private const string Completed = "Voltooid";
        private const string Cancelled = "Geannuleerd";

        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private static DateTime Today =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date;

        private static readonly string[] TodayTimes = ["09:00", "11:30", "14:00", "16:00"];

        /// <summary>The ids that tests need from the agenda of <see cref="ArrangeAgendaAsync"/>.</summary>
        private sealed record Agenda(int Nine, int Cancelled);

        // =========================================================
        // Helpers
        // =========================================================

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        /// <summary>
        /// Gives Dr. De Vries: yesterday 11:00, today 09:00 / 11:30 / 14:00 (planned) and 16:00 (cancelled),
        /// tomorrow 10:00. Dr. Bakker has an appointment today at 10:00 that must not be visible.
        /// Today's appointments are created out of order on purpose.
        /// </summary>
        private static async Task<Agenda> ArrangeAgendaAsync()
        {
            var today = Today;

            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, today.AddDays(-1).AddHours(11));
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, today.AddHours(14));
            var nine = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, today.AddHours(9));
            await AfsAppointmentsQueries.CreateAppointmentAsync(Anna, DeVries, today.AddHours(11).AddMinutes(30));
            var cancelled = await AfsAppointmentsQueries.CreateAppointmentAsync(
                Anna, DeVries, today.AddHours(16), AppointmentStatus.Geannuleerd);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, today.AddDays(1).AddHours(10));

            await AfsAppointmentsQueries.CreateAppointmentAsync(Anna, Bakker, today.AddHours(10));

            return new Agenda(nine, cancelled);
        }

        private SpecialistAppointmentsPage OpenAppointments()
        {
            new LoginPage(Driver).LoginAs(DeVriesEmail);

            var page = new SpecialistAppointmentsPage(Driver).Open();
            // The day overview opens on the day of the next appointment; these tests start on today.
            page.SelectDate(Today);
            return page;
        }

        private static string[] Times(IEnumerable<AppointmentRow> rows) => [.. rows.Select(r => r.Time)];

        private static string[] Patients(IEnumerable<AppointmentRow> rows) => [.. rows.Select(r => r.Patient)];

        private static string[] Statuses(IEnumerable<AppointmentRow> rows) => [.. rows.Select(r => r.Status)];

        // =========================================================
        // AC-ZKH-03_1 – Afspraken van vandaag
        // =========================================================

        [TestMethod, TestCategory("TC-ZKH-03_1_1")]
        public async Task TC_ZKH_03_1_1_Specialist_OpentAfspraken_ZietEigenAfsprakenVanVandaagOpTijd()
        {
            // Arrange
            await ArrangeAgendaAsync();

            // Act
            var page = OpenAppointments();
            page.WaitForDay(Today, TodayTimes);

            // Assert: only today's appointments of this specialist; not yesterday, tomorrow or Dr. Bakker's 10:00
            var rows = page.ReadRows();
            CollectionAssert.AreEqual(TodayTimes, Times(rows));
            CollectionAssert.AreEqual(new[] { Jan, Anna, Piet, Anna }, Patients(rows));
            CollectionAssert.AreEqual(new[] { Planned, Planned, Planned, Cancelled }, Statuses(rows));
        }

        // =========================================================
        // AC-ZKH-03_2 – Afspraak filteren op datum
        // =========================================================

        [TestMethod, TestCategory("TC-ZKH-03_2_1")]
        public async Task TC_ZKH_03_2_1_Specialist_FiltertOpDatum_ZietAlleenAfsprakenVanDieDag()
        {
            // Arrange
            await ArrangeAgendaAsync();
            var page = OpenAppointments();
            page.WaitForDay(Today, TodayTimes);

            // Act + Assert: yesterday via the previous-day button
            page.GoToPreviousDay();
            page.WaitForDay(Today.AddDays(-1), ["11:00"]);
            CollectionAssert.AreEqual(new[] { Piet }, Patients(page.ReadRows()));

            // Act + Assert: tomorrow via the date field
            page.SelectDate(Today.AddDays(1));
            page.WaitForDay(Today.AddDays(1), ["10:00"]);
            CollectionAssert.AreEqual(new[] { Jan }, Patients(page.ReadRows()));

            // Act + Assert: back to today
            page.SelectDate(Today);
            page.WaitForDay(Today, TodayTimes);
            CollectionAssert.AreEqual(new[] { Jan, Anna, Piet, Anna }, Patients(page.ReadRows()));
        }

        [TestMethod, TestCategory("TC-ZKH-03_2_2")]
        public async Task TC_ZKH_03_2_2_Specialist_KiestDagZonderAfspraken_ZietLegeMelding()
        {
            // Arrange
            await ArrangeAgendaAsync();
            var page = OpenAppointments();
            page.WaitForDay(Today, TodayTimes);
            var emptyDay = Today.AddDays(7);

            // Act
            page.SelectDate(emptyDay);
            page.WaitForDay(emptyDay, []);

            // Assert
            Assert.AreEqual("Er zijn geen afspraken gevonden op deze datum.", page.EmptyMessageText);
            Assert.IsEmpty(page.ReadRows());
        }

        // =========================================================
        // AC-ZKH-03_3 – Afspraak voltooien
        // =========================================================

        [TestMethod, TestCategory("TC-ZKH-03_3_1")]
        public async Task TC_ZKH_03_3_1_Specialist_VoltooitAfspraak_AfspraakIsVoltooidEnNietTeHeropenen()
        {
            // Arrange
            var agenda = await ArrangeAgendaAsync();
            var page = OpenAppointments();
            page.WaitForDay(Today, TodayTimes);

            // Act
            page.Complete(agenda.Nine);
            page.WaitForStatus(agenda.Nine, Completed);
            page.Refresh();
            // After a refresh the overview opens on the next appointment's day again, so go back to today
            page.SelectDate(Today);
            page.WaitForDay(Today, TodayTimes);

            // Assert: completed after a refresh, no way back, the others untouched
            var rows = page.ReadRows();
            CollectionAssert.AreEqual(new[] { Completed, Planned, Planned, Cancelled }, Statuses(rows));
            CollectionAssert.AreEqual(new[] { false, true, true, false }, rows.Select(r => r.CanComplete).ToArray());
            Assert.AreEqual(1, rows[0].ActionCount);
            Assert.IsFalse(rows[0].CanComplete);
            Assert.AreEqual(
                nameof(AppointmentStatus.Voltooid),
                await AfsAppointmentsQueries.AppointmentStatusAsync(agenda.Nine));
        }

        [TestMethod, TestCategory("TC-ZKH-03_3_2")]
        public async Task TC_ZKH_03_3_2_Specialist_ZietGeannuleerdeAfspraak_KanDezeNietVoltooien()
        {
            // Arrange
            var agenda = await ArrangeAgendaAsync();

            // Act
            var page = OpenAppointments();
            page.WaitForDay(Today, TodayTimes);

            // Assert
            var row = page.ReadRows().Single(r => r.Id == agenda.Cancelled);
            Assert.AreEqual(Cancelled, row.Status);
            Assert.IsFalse(row.CanComplete);
        }
    }
}