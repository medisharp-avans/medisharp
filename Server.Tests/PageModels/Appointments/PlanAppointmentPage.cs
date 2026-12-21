using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Appointments
{
    public class PlanAppointmentPage(IWebDriver driver) : BasePage(driver)
    {
        private readonly StepFormComponent _steps = new(driver);

        public PlanAppointmentPage Open()
        {
            Navigate("afspraken/nieuw-specialist");
            _steps.WaitForStep("patient");
            return this;
        }

        // =========================================================
        // Navigatie tussen de stappen
        // =========================================================

        public string CurrentStepId => _steps.CurrentStepId;

        public PlanAppointmentPage NextStep(string expectedStepId)
        {
            _steps.Next(expectedStepId);
            return this;
        }

        public PlanAppointmentPage PreviousStep(string expectedStepId)
        {
            _steps.Previous(expectedStepId);
            return this;
        }

        // =========================================================
        // Eén methode per stap (vullen, niet doorgaan)
        // =========================================================

        /// <summary>Stap "patient": patiënt selecteren.</summary>
        public PlanAppointmentPage FillPatientStep(string patient)
        {
            SelectFromSearch(TestId("patient-id"), patient, "patiënt");
            return this;
        }

        /// <summary>Typt vrije tekst in het patiëntveld, zonder een patiënt uit de lijst te kiezen.</summary>
        public PlanAppointmentPage TypePatient(string text)
        {
            TypeInSearch(TestId("patient-id"), text, "patiënt");

            // Sluit de suggestielijst, zodat die de knoppen eronder niet bedekt.
            Driver.FindElement(TestId("patient-id")).SendKeys(Keys.Escape);
            return this;
        }

        /// <summary>Stap "care": behandelcode selecteren.</summary>
        public PlanAppointmentPage FillCareStep(string treatmentCode = "KNO002")
        {
            SelectFromSearch(TestId("treatment-code"), treatmentCode, "behandelcode");
            return this;
        }

        /// <summary>Stap "details": starttijd, reden, urgentie en optioneel een vragenlijst.</summary>
        public PlanAppointmentPage FillDetailsStep(
            DateTime startTime,
            string reason = "Testafspraak",
            ReferralUrgency urgency = ReferralUrgency.Regulier,
            string? questionnaire = null)
        {
            TypeInDatePicker(
                TestId("start-time"),
                startTime,
                "starttijd");

            Type(TestId("reason"), reason, "reden");
            Select(TestId("urgency"), ((int)urgency).ToString(), "urgentie");

            if (!string.IsNullOrWhiteSpace(questionnaire))
            {
                Type(TestId("questionnaire"), questionnaire, "vragenlijst");
            }

            return this;
        }

        /// <summary>Vult alle stappen in en stopt op de controle-stap. Daarna kun je Submit() aanroepen.</summary>
        public PlanAppointmentPage FillForm(
            string patient,
            DateTime startTime,
            string treatmentCode = "KNO002",
            string reason = "Testafspraak",
            ReferralUrgency urgency = ReferralUrgency.Regulier,
            string? questionnaire = null)
        {
            FillPatientStep(patient).NextStep("care");
            FillCareStep(treatmentCode).NextStep("details");
            FillDetailsStep(startTime, reason, urgency, questionnaire).NextStep("review");

            return this;
        }

        /// <summary>
        /// Vult patiënt, behandeling en details in en blijft op de detailstap.
        /// Daarna kun je NextStep("review") of NextStepExpectingError(...) aanroepen.
        /// </summary>
        public PlanAppointmentPage FillUntilDetails(
            string patient,
            DateTime startTime,
            string treatmentCode = "KNO002",
            string reason = "Testafspraak")
        {
            FillPatientStep(patient).NextStep("care");
            FillCareStep(treatmentCode).NextStep("details");
            FillDetailsStep(startTime, reason);

            return this;
        }

        /// <summary>
        /// Klikt op "Volgende" en wacht op de foutmelding onder het veld; de pagina blijft dan op dezelfde stap.
        /// </summary>
        /// <param name="fieldId">Het id van het veld, bijvoorbeeld "startTime" of "patientId".</param>
        public PlanAppointmentPage NextStepExpectingError(string fieldId)
        {
            Click(TestId("step-next"), "Volgende");
            WaitForFieldError(fieldId);
            return this;
        }

        // =========================================================
        // Foutmeldingen bij een veld
        // =========================================================

        private static By FieldErrorBy(string fieldId) => By.Id($"{fieldId}-error");

        public void WaitForFieldError(string fieldId) => Driver.WaitForElement(FieldErrorBy(fieldId));

        public bool HasFieldError(string fieldId) => Exists(FieldErrorBy(fieldId));

        /// <summary>De melding onder een veld, bijvoorbeeld FieldError("startTime").</summary>
        public string FieldError(string fieldId) => Driver.FindElement(FieldErrorBy(fieldId)).Text;

        // =========================================================
        // Controle-stap
        // =========================================================

        /// <summary>De waarde in het overzicht, bijvoorbeeld ReviewValue("patient").</summary>
        public string ReviewValue(string field) =>
            Driver.WaitForElement(TestId($"summary-{field}")).Text;

        /// <summary>Klikt op "Wijzig" bij een veld in het overzicht en wacht op de bijbehorende stap.</summary>
        public PlanAppointmentPage EditFromReview(string field, string expectedStepId)
        {
            Click(TestId($"summary-edit-{field}"), $"Wijzig {field}");
            _steps.WaitForStep(expectedStepId);
            return this;
        }

        /// <summary>Alleen mogelijk op de controle-stap.</summary>
        public PlanAppointmentPage Submit()
        {
            Click(TestId("submit"), "Afspraak aanmaken");
            return this;
        }

        // =========================================================
        // Meldingen
        // =========================================================

        public void WaitForMessage()
        {
            Driver.WaitForElement(TestId("message"));
        }

        /// <summary>
        /// Wacht op een succesmelding. Gebruik dit na een tweede poging op dezelfde pagina,
        /// anders kan de oude foutmelding nog even in beeld staan.
        /// </summary>
        public void WaitForSuccessMessage() =>
            Driver.WaitForElement(By.CssSelector("[data-testid='message'][role='status']"));

        public void WaitForErrorMessage() =>
            Driver.WaitForElement(By.CssSelector("[data-testid='message'][role='alert']"));

        public bool HasMessage => Exists(TestId("message"));

        public string Message =>
            Driver.FindElement(TestId("message")).Text;

        public bool HasSuccessMessage =>
            Driver.FindElement(TestId("message"))
                .GetAttribute("role") == "status";

        public bool HasErrorMessage =>
            Driver.FindElement(TestId("message"))
                .GetAttribute("role") == "alert";

        // =========================================================
        // Na het aanmaken
        // =========================================================

        /// <summary>After a successful booking the specialist is back on /afspraken, which shows the confirmation.</summary>
        public bool IsBackOnOverview => new Uri(Driver.Url).AbsolutePath.TrimEnd('/') == "/afspraken";

        public bool IsStepFormShown => Exists(TestId("step-form"));

        /// <summary>Clicks "Nieuwe vervolgafspraak" on the overview and waits for an empty form.</summary>
        public PlanAppointmentPage PlanAnother()
        {
            Click(By.LinkText("Nieuwe vervolgafspraak"), "Nieuwe vervolgafspraak");
            _steps.WaitForStep("patient");
            return this;
        }

        /// <summary>Alleen de velden van de huidige stap staan in de pagina.</summary>
        public bool HasField(string id) => Exists(TestId(id));
    }
}