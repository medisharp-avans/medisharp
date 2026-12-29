using Microsoft.EntityFrameworkCore;
using Server.Tests.PageModels;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.EndToEnd.PatientPortal
{
    /// <summary>
    /// End-to-end tests voor PAT-02b – Afspraken inzien, inclusief uit het verleden en geannuleerde.
    /// De afspraken liggen expres buiten de periode van -30 / +90 dagen die medewerkers zien.
    /// </summary>
    [TestClass]
    public class PAT_02b_Tests : EndToEndTestBase
    {
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string DeVries = "Dr. De Vries";
        private const string Bakker = "Dr. Bakker";
        private const string JanEmail = "jan.jansen@test.nl";
        private const string Location = "Onderwijsboulevard 215";

        private int _later, _soon, _lastYear, _longAgo, _cancelled, _cancelledLate, _other;

        protected override Func<DbContext, Task>? GetTestDataInitializer() => Afs04TestDataInitializer.SeedAsync;

        private static DateTime Day(int days) => DateTime.Today.AddDays(days).AddHours(10);

        private static Task<int> CreateAsync(string patient, string specialist, int days, AppointmentStatus status) =>
            AfsAppointmentsQueries.CreateAppointmentAsync(patient, specialist, Day(days), status);

        /// <summary>Maakt de afspraken aan (niet op volgorde) en opent het overzicht als Jan.</summary>
        private async Task<AppointmentsOverviewPage> OpenAsJanAsync()
        {
            _later = await CreateAsync(Jan, Bakker, 200, AppointmentStatus.Ingepland);
            _soon = await CreateAsync(Jan, DeVries, 5, AppointmentStatus.Ingepland);
            _longAgo = await CreateAsync(Jan, Bakker, -1500, AppointmentStatus.Voltooid);
            _lastYear = await CreateAsync(Jan, DeVries, -365, AppointmentStatus.Voltooid);
            _cancelled = await CreateAsync(Jan, DeVries, 20, AppointmentStatus.Geannuleerd);
            _cancelledLate = await CreateAsync(Jan, DeVries, -10, AppointmentStatus.TeLaatGeannuleerd);
            _other = await CreateAsync(Piet, Bakker, 6, AppointmentStatus.Ingepland);

            new LoginPage(Driver).LoginAs(JanEmail);
            return new AppointmentsOverviewPage(Driver).OpenAsPatient();
        }

        // AC-PAT-02b_1 – Geplande afspraken
        [TestMethod, TestCategory("TC-PAT-02b_1_1")]
        public async Task TC_PAT_02b_1_1_Patient_ZietKomendeAfspraken_EerstvolgendeBovenaan()
        {
            var page = await OpenAsJanAsync();

            CollectionAssert.AreEqual(new[] { _soon, _later }, page.RowIds.Take(2).ToList());
            Assert.IsTrue(page.IsUpcoming(_soon));
            Assert.IsTrue(page.IsUpcoming(_later));

            var row = page.RowText(_soon);
            StringAssert.Contains(row, DeVries);
            StringAssert.Contains(row, "10:00");
            StringAssert.Contains(row, Location);
        }

        // AC-PAT-02b_2 – Afgeronde afspraken
        [TestMethod, TestCategory("TC-PAT-02b_2_1")]
        public async Task TC_PAT_02b_2_1_Patient_ZietAfgerondeAfspraken_OokVanJarenGeleden()
        {
            var page = await OpenAsJanAsync();

            CollectionAssert.AreEqual(new[] { _soon, _later, _cancelled, _cancelledLate, _lastYear, _longAgo }, page.RowIds);
            Assert.AreEqual("Afgerond", page.StatusOf(_longAgo));
            Assert.IsFalse(page.IsUpcoming(_longAgo));
            StringAssert.Contains(page.RowText(_longAgo), Location);
        }

        [TestMethod, TestCategory("TC-PAT-02b_2_2")]
        public async Task TC_PAT_02b_2_2_Patient_ZietGeenAfsprakenVanEenAnder()
        {
            var page = await OpenAsJanAsync();

            Assert.IsFalse(page.HasRow(_other));
        }

        // AC-PAT-02b_3 – Geannuleerde afspraak blijft zichtbaar
        [TestMethod, TestCategory("TC-PAT-02b_3_1")]
        public async Task TC_PAT_02b_3_1_GeannuleerdeAfspraak_StaatErNogBij()
        {
            var page = await OpenAsJanAsync();

            Assert.AreEqual("Geannuleerd", page.StatusOf(_cancelled));
            Assert.IsFalse(page.IsUpcoming(_cancelled));
        }

        // AC-PAT-02b_4 – Patiënt kan filteren op afspraken
        [TestMethod, TestCategory("TC-PAT-02b_4_1")]
        public async Task TC_PAT_02b_4_1_Patient_FiltertOpStatus()
        {
            var page = await OpenAsJanAsync();

            CollectionAssert.AreEqual(new[] { _soon, _later }, page.FilterOn("Ingepland").RowIds);
            CollectionAssert.AreEqual(new[] { _lastYear, _longAgo }, page.FilterOn("Voltooid").RowIds);
            CollectionAssert.AreEqual(new[] { _cancelled, _cancelledLate }, page.FilterOn("Geannuleerd").RowIds);
        }
    }
}
