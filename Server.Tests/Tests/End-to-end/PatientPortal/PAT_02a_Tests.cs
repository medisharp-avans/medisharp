using Microsoft.EntityFrameworkCore;
using Server.Tests.PageModels;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.EndToEnd.PatientPortal
{
    /// <summary>
    /// End-to-end tests voor PAT-02a – Voorschrijvingen inzien uit het verleden.
    /// Jan Jansen heeft drie voorschrijvingen (vorige maand, vorig jaar, 12 jaar geleden), Piet Pietersen een.
    /// </summary>
    [TestClass]
    public class PAT_02a_Tests : EndToEndTestBase
    {
        private const string JanEmail = "jan.jansen@test.nl";

        protected override Func<DbContext, Task>? GetTestDataInitializer() => new Pat02aTestDataInitializer().SeedAsync;

        private PrescriptionsPage OpenAsJan()
        {
            new LoginPage(Driver).LoginAs(JanEmail);
            return new PrescriptionsPage(Driver).Open();
        }

        // =========================================================
        // AC-PAT-02a_1 – Nieuwste bovenaan
        // =========================================================

        [TestMethod, TestCategory("TC-PAT-02a_1_1")]
        public void TC_PAT_02a_1_1_Patient_ZietVoorschrijvingen_NieuwsteBovenaan()
        {
            var page = OpenAsJan();

            CollectionAssert.AreEqual(
                new[] { Pat02aTestDataInitializer.Newest, Pat02aTestDataInitializer.LastYear, Pat02aTestDataInitializer.TwelveYearsAgo },
                page.Medications);
        }

        [TestMethod, TestCategory("TC-PAT-02a_1_2")]
        public void TC_PAT_02a_1_2_Patient_ZietViaMedischDossier_AlleenEigenVoorschrijvingen()
        {
            new LoginPage(Driver).LoginAs(JanEmail);
            var navigation = new PortalNavigation(Driver);
            navigation.GoToMedicalFile();
            navigation.GoToPrescriptions();
            var page = new PrescriptionsPage(Driver).WaitUntilLoaded();

            Assert.AreEqual(3, page.Medications.Count);
            CollectionAssert.DoesNotContain(page.Medications, Pat02aTestDataInitializer.OtherPatient);
        }

        // =========================================================
        // AC-PAT-02a_2 – Oude voorschrijvingen blijven zichtbaar
        // =========================================================

        [TestMethod, TestCategory("TC-PAT-02a_2_1")]
        public void TC_PAT_02a_2_1_VoorschrijvingVan12JaarGeleden_IsNogZichtbaar()
        {
            var page = OpenAsJan();

            var start = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-12);
            var row = page.RowText(Pat02aTestDataInitializer.TwelveYearsAgo);

            StringAssert.Contains(row, $"{start.Day}-{start.Month}-{start.Year}");
            StringAssert.Contains(row, "Dr. Bakker");
        }

        [TestMethod, TestCategory("TC-PAT-02a_2_2")]
        public void TC_PAT_02a_2_2_OudeVoorschrijving_StaatAlsAfgelopen()
        {
            var page = OpenAsJan();

            Assert.AreEqual("Afgelopen", page.StatusOf(Pat02aTestDataInitializer.TwelveYearsAgo));
        }
    }
}
