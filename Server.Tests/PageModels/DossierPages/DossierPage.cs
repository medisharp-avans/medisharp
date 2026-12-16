using OpenQA.Selenium;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.Utils;
using System;
using System.Collections.Generic;
using System.Text;

namespace Server.Tests.PageModels.DossierPages
{
    public class DossierPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By ResearchResultsLink = Id("PatientMedicalResults-link");

        public DossierPage Open()
        {
            Navigate("medisch-dossier");
            Driver.WaitForUrl("medisch-dossier");
            Driver.WaitForElement(ResearchResultsLink);
            return this;
        }

        public MedicalResultsPage OpenResearchResultsPgae()
        {
            var element = Driver.WaitForElement(ResearchResultsLink);
            element.Click();
            Driver.WaitForUrl("medisch-dossier/onderzoeksresultaten");
            return new MedicalResultsPage();
        }
    }
}
