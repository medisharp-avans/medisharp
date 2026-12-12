using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Utils;

namespace Server.Tests.Tests.EndToEnd
{
    /// <summary>
    /// End-to-end tests for AFS-04b – Afspraak verzetten.
    /// Test cases: "Testcases - AFS", section AFS-04b (TC-AFS-04b_x_y).
    /// Dates are workdays relative to today, so the slots fall within the 09:00–17:00 working hours.
    /// </summary>
    [TestClass]
    public class AFS_04b_Tests : EndToEndTestBase
    {
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string DeVries = "Dr. De Vries";
        private const string Bakker = "Dr. Bakker";

        private const string JanEmail = "jan.jansen@test.nl";
        private const string DeVriesEmail = "devries@test.nl";

        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        /// <summary>The n-th workday after today (Dutch time), at midnight.</summary>
        private static DateTime Workday(int n)
        {
            var day = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date;
            while (n > 0)
            {
                day = day.AddDays(1);
                if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) n--;
            }
            return day;
        }

        private static DateTime OldStart => Workday(2).AddHours(10);
        private static DateTime NewStart => Workday(6).AddHours(11);

        protected override Func<DbContext, Task>? GetTestDataInitializer() => TestAFS04DataInitializer.SeedAsync;

        private AppointmentsOverviewPage OpenOverviewAs(string email)
        {
            new LoginPage(Driver).LoginAs(email);
            return new AppointmentsOverviewPage(Driver).Open();
        }

        private static async Task<(DateTime Start, DateTime End)> TimesAsync(int id)
        {
            var row = (await TestDatabase.QueryAsync("SELECT StartTime, EndTime FROM Appointments WHERE Id = @id",
                new SqlParameter("@id", id))).Rows[0];
            // Stored as UTC, the tests think in Dutch time.
            return (ConvertDateTimeTo.DutchTime((DateTime)row["StartTime"]), ConvertDateTimeTo.DutchTime((DateTime)row["EndTime"]));
        }

        // =========================================================
        // AC-AFS-04b_1 – Afspraak verzetten
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04b_1_1")]
        public async Task TC_AFS_04b_1_1_Medewerker_VerzetAfspraakNaarVrijTijdslot_NieuweTijdEnOudTijdslotVrij()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            var overview = OpenOverviewAs(TestAFS04DataInitializer.EmployeeEmail);

            overview.StartReschedule(id).ChooseSlot(NewStart).ConfirmReschedule();

            StringAssert.Contains(overview.WaitForMessage(), "De afspraak is verzet naar");
            Assert.AreEqual((NewStart, NewStart.AddHours(1)), await TimesAsync(id), "De duur van een uur moet gelijk blijven.");
            Assert.AreEqual(0, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, OldStart));

            // Het oude tijdslot is weer vrij voor een andere patiënt.
            Assert.IsGreaterThan(0, await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, OldStart));
        }

        [TestMethod, TestCategory("TC-AFS-04b_1_2")]
        public async Task TC_AFS_04b_1_2_Specialist_VerzetEigenAfspraak()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            var overview = OpenOverviewAs(DeVriesEmail);

            overview.StartReschedule(id).ChooseSlot(NewStart).ConfirmReschedule();

            overview.WaitForMessage();
            Assert.AreEqual(NewStart, (await TimesAsync(id)).Start);
        }

        [TestMethod, TestCategory("TC-AFS-04b_1_3")]
        public async Task TC_AFS_04b_1_3_Tijdsloten_AlleenVrijeTijdenVanDezelfdeSpecialist()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            // Dr. De Vries is op NewStart bezet; Dr. Bakker is op een ander moment bezet, dat mag geen verschil maken.
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, NewStart);
            var bakkerBusy = Workday(3).AddHours(14);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, bakkerBusy);

            var slots = OpenOverviewAs(TestAFS04DataInitializer.EmployeeEmail).StartReschedule(id).OfferedSlotStarts();

            Assert.IsNotEmpty(slots);
            Assert.DoesNotContain(NewStart, slots, "Een bezet tijdstip van dezelfde specialist wordt aangeboden.");
            Assert.DoesNotContain(OldStart, slots, "Het huidige tijdstip is geen nieuw tijdslot.");
            Assert.Contains(bakkerBusy, slots, "De agenda van een andere specialist hoort geen invloed te hebben.");
            Assert.IsTrue(slots.All(s => s.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)));
            Assert.IsTrue(slots.All(s => s.TimeOfDay >= TimeSpan.FromHours(9) && s.TimeOfDay <= TimeSpan.FromHours(16)));
        }

        [TestMethod, TestCategory("TC-AFS-04b_1_5")]
        public async Task TC_AFS_04b_1_5_Patient_KanNietVerzetten()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            var overview = OpenOverviewAs(JanEmail);

            Assert.IsFalse(overview.HasRescheduleButton(id));
            var (status, _) = BrowserApi.PostWithResponse(Driver, $"api/appointments/{id}/reschedule",
                new { startTime = NewStart.ToString("yyyy-MM-ddTHH:mm:ss") });

            Assert.AreEqual(403, status);
            Assert.AreEqual(OldStart, (await TimesAsync(id)).Start);
        }

        [TestMethod, TestCategory("TC-AFS-04b_1_5")]
        public async Task TC_AFS_04b_1_5_Specialist_KanAfspraakVanAndereSpecialistNietVerzetten()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, OldStart);
            new LoginPage(Driver).LoginAs(DeVriesEmail);

            var (status, _) = BrowserApi.PostWithResponse(Driver, $"api/appointments/{id}/reschedule",
                new { startTime = NewStart.ToString("yyyy-MM-ddTHH:mm:ss") });

            // Same answer as for an id that does not exist, so ids cannot be tried out (CR 2.5).
            Assert.AreEqual(404, status);
            Assert.AreEqual(OldStart, (await TimesAsync(id)).Start);
        }

        // =========================================================
        // AC-AFS-04b_2 – Nieuw tijdslot is net bezet
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04b_2_1")]
        public async Task TC_AFS_04b_2_1_TijdslotNetDoorIemandAndersGeboekt_AfspraakBlijftOngewijzigdMetMelding()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            var overview = OpenOverviewAs(TestAFS04DataInitializer.EmployeeEmail);
            overview.StartReschedule(id).ChooseSlot(NewStart);

            // Iemand anders boekt het gekozen tijdslot net eerder.
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, NewStart);
            overview.ConfirmReschedule();

            Assert.AreEqual("Dit tijdslot is niet meer beschikbaar.", overview.RescheduleErrorText);
            Assert.AreEqual((OldStart, OldStart.AddHours(1)), await TimesAsync(id));
            Assert.DoesNotContain(NewStart, overview.OfferedSlotStarts(), "Het bezette tijdslot staat nog in de lijst.");
        }
    }
}
