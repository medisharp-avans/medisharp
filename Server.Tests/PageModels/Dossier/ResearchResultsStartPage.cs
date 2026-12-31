using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Dossier
{
    /// <summary>Startpagina onderzoeksresultaten voor de specialist (/onderzoeksresultaten).</summary>
    public class ResearchResultStartPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By SpecialistOverviewLink = By.CssSelector("a[href*='/onderzoeksresultaten/specialist']");
        private static readonly By NewResultLink = By.CssSelector("a[href*='/onderzoeksresultaten/nieuw']");

        public ResearchResultStartPage Open()
        {
            Navigate("onderzoeksresultaten");
            Driver.WaitForElement(NewResultLink);
            return this;
        }

        public MedicalResultsPage OpenSpecialistOverview()
        {
            Click(SpecialistOverviewLink, "Aangemaakte onderzoeksresultaten");
            return new MedicalResultsPage(Driver).WaitForLoaded();
        }

        public NewResearchResultsPage OpenNewResearchResult()
        {
            Click(NewResultLink, "Nieuw onderzoeksresultaat");
            return new NewResearchResultsPage(Driver).WaitForLoaded();
        }
    }
}