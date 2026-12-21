using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Server.Models.Enums;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd
{
    [TestClass]
    public class AFS_09_Tests : EndToEndTestBase
    {
        private const string Patient = "Jan Jansen";
        private const string PatientEmail = "jan.jansen@test.nl";
        private const string DeVries = "Dr. De Vries";
        private const string DeVriesEmail = "devries@test.nl";
        private const string EmployeeEmail = "medewerker.a@test.nl";
        private const string Location = "Onderwijsboulevard 215, 5223 DE 's-Hertogenbosch";

        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private static DateTime WindowStart =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date.AddDays(1);

        private static DateTime WindowEnd => WindowStart.AddDays(21);

        private static DateTime FirstSlot
        {
            get
            {
                var day = WindowStart;
                while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    day = day.AddDays(1);

                return day.AddHours(9);
            }
        }

        protected override Func<DbContext, Task>? GetTestDataInitializer() =>
            new BaseTestDataInitializer().SeedAsync;

        [TestInitialize]
        public async Task ArrangeTestDataAsync()
        {
            await AfsAppointmentsQueries.MakeOnlyAvailableAsync(
                DeVries,
                Specialism.KNO,
                WindowStart,
                WindowEnd);
        }

        [TestMethod, TestCategory("TC-AFS-09_1")]
        public async Task TC_AFS_09_1_Email_bij_een_nieuwe_afspraak()
        {
            new LoginPage(Driver).LoginAs(DeVriesEmail);
            var mailsBefore = TestMailbox.Snapshot();

            var plan = new PlanAppointmentPage(Driver).Open();
            plan.FillForm(Patient, FirstSlot).Submit();
            plan.WaitForSuccessMessage();
            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);

            var email = TestMailbox.WaitForMailTo(PatientEmail, mailsBefore);
            var culture = CultureInfo.GetCultureInfo("nl-NL");
            var date = FirstSlot.ToString("dddd d MMMM yyyy", culture);

            StringAssert.Contains(email, $"To: {PatientEmail}");
            StringAssert.Contains(email, "Subject: Bevestiging van uw afspraak van Heelmeesters.");
            StringAssert.Contains(email, $"Datum: {date}");
            StringAssert.Contains(email, $"Tijd: {FirstSlot:HH:mm} - {FirstSlot.AddHours(1):HH:mm}");
            StringAssert.Contains(email, $"Specialist: {DeVries}");
            StringAssert.Contains(email, $"Locatie: {Location}");
        }

        [TestMethod, TestCategory("TC-AFS-09_2")]
        public async Task TC_AFS_09_2_Email_bij_wijziging()
        {
            var oldStart = FirstSlot;
            var newStart = FirstSlot.AddDays(7); // zelfde weekdag, binnen de planningsperiode

            var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
                Patient, DeVries, oldStart);

            new LoginPage(Driver).LoginAs(DeVriesEmail);
            var mailsBefore = TestMailbox.Snapshot();

            var overview = new AppointmentsOverviewPage(Driver).Open();
            overview.StartReschedule(appointmentId)
                .ChooseSlot(newStart)
                .ConfirmReschedule();

            StringAssert.Contains(overview.WaitForMessage(), "De afspraak is verzet naar");

            var email = TestMailbox.WaitForMailTo(PatientEmail, mailsBefore);
            var culture = CultureInfo.GetCultureInfo("nl-NL");
            StringAssert.Contains(email, $"Uw afspraak van {oldStart.ToString("dddd d MMMM yyyy 'om' HH:mm", culture)}");
            StringAssert.Contains(email, $"Datum: {newStart.ToString("dddd d MMMM yyyy", culture)}");
            StringAssert.Contains(email, $"Tijd: {newStart:HH:mm} - {newStart.AddHours(1):HH:mm}");
        }

        [TestMethod, TestCategory("TC-AFS-09_2")]
        public async Task TC_AFS_09_2_Medewerker_VerzetAfspraak_EmailNaarPatient()
        {
            var oldStart = FirstSlot;
            var newStart = FirstSlot.AddDays(7);
            var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
                Patient, DeVries, oldStart);

            new LoginPage(Driver).LoginAs(EmployeeEmail);
            var mailsBefore = TestMailbox.Snapshot();

            var overview = new AppointmentsOverviewPage(Driver).Open();
            overview.StartReschedule(appointmentId)
                .ChooseSlot(newStart)
                .ConfirmReschedule();

            StringAssert.Contains(overview.WaitForMessage(), "De afspraak is verzet naar");

            var email = TestMailbox.WaitForMailTo(PatientEmail, mailsBefore);
            var culture = CultureInfo.GetCultureInfo("nl-NL");
            StringAssert.Contains(email, $"To: {PatientEmail}");
            StringAssert.Contains(email, "Subject: Uw afspraak bij Heelmeesters is verplaatst.");
            StringAssert.Contains(email, $"Uw afspraak van {oldStart.ToString("dddd d MMMM yyyy 'om' HH:mm", culture)}");
            StringAssert.Contains(email, $"Datum: {newStart.ToString("dddd d MMMM yyyy", culture)}");
            StringAssert.Contains(email, $"Tijd: {newStart:HH:mm} - {newStart.AddHours(1):HH:mm}");
        }

        [TestMethod, TestCategory("TC-AFS-09_2")]
        public async Task TC_AFS_09_2_Email_bij_annulering()
        {
            var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
                Patient, DeVries, FirstSlot);

            new LoginPage(Driver).LoginAs(DeVriesEmail);
            var mailsBefore = TestMailbox.Snapshot();

            var overview = new AppointmentsOverviewPage(Driver).Open();
            overview.StartCancel(appointmentId)
                .ConfirmCancel();

            StringAssert.Contains(overview.WaitForMessage(), "De afspraak is geannuleerd");

            var email = TestMailbox.WaitForMailTo(PatientEmail, mailsBefore);
            var date = FirstSlot.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("nl-NL"));
            StringAssert.Contains(email, $"To: {PatientEmail}");
            StringAssert.Contains(email, "Subject: Uw afspraak van Heelmeesters is geannuleerd.");
            StringAssert.Contains(email, $"Datum: {date}");
            StringAssert.Contains(email, $"Tijd: {FirstSlot:HH:mm} - {FirstSlot.AddHours(1):HH:mm}");
            StringAssert.Contains(email, $"Specialist: {DeVries}");
            StringAssert.Contains(email, $"Locatie: {Location}");
        }

        [TestMethod, TestCategory("TC-AFS-09_2")]
        public async Task TC_AFS_09_2_Medewerker_AnnuleertAfspraak_EmailNaarPatient()
        {
            var appointmentId = await AfsAppointmentsQueries.CreateAppointmentAsync(
                Patient, DeVries, FirstSlot);

            new LoginPage(Driver).LoginAs(EmployeeEmail);
            var mailsBefore = TestMailbox.Snapshot();

            var overview = new AppointmentsOverviewPage(Driver).Open();
            overview.StartCancel(appointmentId)
                .ConfirmCancel();

            StringAssert.Contains(overview.WaitForMessage(), "De afspraak is geannuleerd");

            var email = TestMailbox.WaitForMailTo(PatientEmail, mailsBefore);
            var date = FirstSlot.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("nl-NL"));
            StringAssert.Contains(email, $"To: {PatientEmail}");
            StringAssert.Contains(email, "Subject: Uw afspraak van Heelmeesters is geannuleerd.");
            StringAssert.Contains(email, $"Datum: {date}");
            StringAssert.Contains(email, $"Tijd: {FirstSlot:HH:mm} - {FirstSlot.AddHours(1):HH:mm}");
            StringAssert.Contains(email, $"Specialist: {DeVries}");
            StringAssert.Contains(email, $"Locatie: {Location}");
        }
    }
}