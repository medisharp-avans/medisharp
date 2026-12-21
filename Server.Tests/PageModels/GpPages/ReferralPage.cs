using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Models.DTO.Requests;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.GpPages;

/// <summary>Controls the referral form and opens the queue through normal portal navigation.</summary>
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
        if (request.Specialism is not null) SelectWhenAvailable("referral-specialty", request.Specialism);
        if (request.Specialism is not null && request.TreatmentCode is not null)
            SelectWhenAvailable("referral-treatment", request.TreatmentCode);
        TypeIfPresent("referral-reason", request.ReasonForReferral);
        SelectWhenAvailable("referral-urgency", request.Urgency?.ToString());
        TypeIfPresent("referral-medical-information", request.MedicalInformation);
        new SelectElement(Driver.WaitForElement(By.Id("referral-medication"))).SelectByText(request.Medication!);
        new SelectElement(Driver.WaitForElement(By.Id("referral-allergies"))).SelectByText(request.Allergies!);
    }

    public void Attach(string path) => Driver.WaitForElement(By.Id("referral-attachments")).SendKeys(path);

    public void Submit() => Click(By.CssSelector("form button[type='submit']"), "Verwijzing opslaan");

    public void WaitForConfirmation() =>
        Driver.WaitForElement(By.XPath("//*[@role='status' and contains(., 'De verwijzing is opgeslagen')]"));

    public string WaitForError() => Driver.WaitForElement(By.CssSelector("form [role='alert']")).Text;

    public string ValidationMessage(string fieldId) =>
        Driver.WaitForElement(By.Id(fieldId)).GetDomProperty("validationMessage") ?? "";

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

    private void SelectWhenAvailable(string id, string? value)
    {
        if (value is null) return;
        var control = By.Id(id);
        var select = new WebDriverWait(Driver, TestSettings.Timeout).Until(browser =>
        {
            var element = browser.FindElements(control).FirstOrDefault();
            if (element is null || !element.Enabled) return null;
            var options = new SelectElement(element);
            return options.Options.Any(option => option.Enabled && option.GetDomProperty("value") == value)
                ? options
                : null;
        });
        select.SelectByValue(value);
    }
}
