using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.GeneralPractitionerPortal;

/// <summary>
/// Controls the referral form and opens the queue through normal portal navigation. Specialism, treatment code,
/// medication and allergies are lists (type the text of a suggestion and it is added); urgency is a plain select.
/// </summary>
public class ReferralPage(IWebDriver driver) : BasePage(driver)
{
    public void OpenForm() => Click(By.LinkText("Nieuwe verwijzing"));

    public void Fill(CreateReferralIntakeDTO request)
    {
        TypeIfPresent("patient-bsn", request.Bsn);
        TypeIfPresent("patient-first-name", request.PatientFirstName);
        TypeIfPresent("patient-name-prefix", request.PatientNamePrefix);
        TypeIfPresent("patient-last-name", request.PatientLastName);
        TypeIfPresent("patient-postal-code", request.PatientPostalCode);
        TypeIfPresent("patient-house-number", request.PatientHouseNumber);
        TypeIfPresent("patient-email", request.PatientEmailAddress);
        TypeIfPresent("patient-phone", request.PatientPhoneNumber);
        if (request.Specialism is not null) ChooseWhenAvailable("referral-specialty", request.Specialism);
        if (request.Specialism is not null && request.TreatmentCode is not null)
            ChooseWhenAvailable("referral-treatment", request.TreatmentCode);
        TypeIfPresent("referral-reason", request.ReasonForReferral);
        if (request.Urgency is not null) Select(By.Id("referral-urgency"), request.Urgency.ToString()!, "Urgentie");
        TypeIfPresent("referral-medical-information", request.MedicalInformation);
        AddToList("referral-medication", request.Medication, "Medicatie");
        AddToList("referral-allergies", request.Allergies, "Allergieën");
    }

    public void Attach(string path) => Driver.WaitForElement(By.Id("referral-attachments")).SendKeys(path);

    public void Submit() => Click(By.CssSelector("form button[type='submit']"), "Verwijzing opslaan");

    public void WaitForConfirmation() =>
        Driver.WaitForElement(By.XPath("//*[@data-testid='referral-saved' and contains(., 'De verwijzing is opgeslagen')]"));

    public string WaitForError() => Driver.WaitForElement(TestId("referral-save-error")).Text;

    // The message shown under a field; the form checks its fields itself, so there is no browser validation bubble.
    public string FieldError(string fieldId) => Driver.WaitForElement(By.Id($"{fieldId}-error")).Text;

    public void OpenQueue()
    {
        Click(By.LinkText("Open verwijzingen"));
        Driver.WaitForElement(By.CssSelector("tbody"));
    }

    public string[] FindOpenReferral(string bsn)
    {
        var columns = Driver.FindElements(By.CssSelector("main table thead th"))
            .Select((header, index) => (
                Label: (header.GetDomProperty("textContent") ?? header.Text).Trim(),
                Index: index))
            .ToDictionary(column => column.Label, column => column.Index, StringComparer.OrdinalIgnoreCase);
        var bsnPosition = columns["BSN"] + 1;
        var row = Driver.WaitForElement(By.XPath(
            $"//main//tbody/tr[td[{bsnPosition}][normalize-space(.)='{bsn}']]"));
        var cells = row.FindElements(By.TagName("td"));
        return [cells[columns["Specialisme"]].Text, cells[columns["Behandelcode"]].Text,
            cells[columns["Naam patiënt"]].Text, cells[columns["BSN"]].Text];
    }

    public bool CanPlanAppointment() =>
        Driver.FindElements(By.CssSelector("main a[href*='/afspraken'], main input[type='datetime-local'], main input[type='time']"))
            .Any(element => element.Displayed);

    private void TypeIfPresent(string id, string? value)
    {
        if (!string.IsNullOrEmpty(value)) Type(By.Id(id), value);
    }

    /// <summary>
    /// Adds an entry to a list field (medication, allergies). Typing the exact text of a suggestion adds it by itself
    /// and empties the field, so there is no suggestion left to click: wait until the field is empty again.
    /// </summary>
    private void AddToList(string id, string? value, string description)
    {
        if (string.IsNullOrEmpty(value)) return;
        TypeInSearch(By.Id(id), value, description);
        new QuickWait(Driver, TestSettings.Timeout) { Message = $"'{value}' was not added to {description}." }
            .Until(d => d.FindElement(By.Id(id)).GetDomProperty("value") == "");
    }

    /// <summary>Types in a searchable select (specialism, treatment code) once it is enabled and clicks the suggestion.</summary>
    private void ChooseWhenAvailable(string id, string? value)
    {
        if (value is null) return;
        new QuickWait(Driver, TestSettings.Timeout).Until(browser =>
            browser.FindElements(By.Id(id)).FirstOrDefault() is { Enabled: true });
        SelectFromSearch(By.Id(id), value, id);
    }
}
