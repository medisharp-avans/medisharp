using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.PatientPortal
{
    /// <summary>
    /// Page model van /medisch-dossier/voorschrijvingen (PAT-02a), alleen voor de patiënt.
    /// Testid's uit PrescriptionsView.vue: prescription-row, prescription-medication, prescriptions-empty, prescriptions-error.
    /// </summary>
    public class PrescriptionsPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Row = TestId("prescription-row");

        public PrescriptionsPage Open()
        {
            Navigate("medisch-dossier/voorschrijvingen");
            return WaitUntilLoaded();
        }

        /// <summary>Wacht tot de lijst, de lege melding of een foutmelding er staat.</summary>
        public PrescriptionsPage WaitUntilLoaded()
        {
            Driver.WaitForElement(By.CssSelector(
                "[data-testid='prescription-row'], [data-testid='prescriptions-empty'], [data-testid='prescriptions-error']"));
            return this;
        }

        /// <summary>De medicijnen in de volgorde waarin ze op de pagina staan.</summary>
        public List<string> Medications =>
            Driver.FindElements(TestId("prescription-medication")).Select(e => e.Text.Trim()).ToList();

        /// <summary>"Lopend" of "Afgelopen" bij de voorschrijving met dit medicijn.</summary>
        public string StatusOf(string medication) =>
            Driver.FindElements(Row).Single(r => r.Text.Contains(medication))
                .FindElement(TestId("prescription-status")).Text.Trim();

        /// <summary>De hele tekst van de voorschrijving met dit medicijn.</summary>
        public string RowText(string medication) =>
            Driver.FindElements(Row).Single(r => r.Text.Contains(medication)).Text;
    }
}
