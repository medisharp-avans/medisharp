using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.SpecialistPortal
{
    /// <summary>
    /// Page model van /profiel, onderdeel "Agenda koppeling".
    /// Testid's: ical-section, ical-submit, message en ical-disconnect. The link field is found by its id (ical-url);
    /// its error is shown under it as ical-url-error.
    /// </summary>
    public class ProfilePage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By IcalUrl = By.Id("ical-url");
        private const string IcalUrlError = "#ical-url-error";
        private static readonly By ConnectButton = TestId("ical-submit");

        public ProfilePage Open()
        {
            Navigate("profiel");
            Driver.WaitForElement(TestId("ical-section"));
            WaitUntilStatusLoaded();
            return this;
        }

        /// <summary>
        /// Waits until the calendar status has been fetched. While it loads, the section shows
        /// "Status ophalen..." and neither the connect form nor the disconnect button exists yet,
        /// so checks like IsConnected or HasConnectForm would read a half-loaded page.
        /// </summary>
        public ProfilePage WaitUntilStatusLoaded()
        {
            Driver.WaitForElement(By.CssSelector(
                "#ical-url, [data-testid='ical-disconnect']"));
            return this;
        }

        // =========================================================
        // Koppelen
        // =========================================================

        /// <summary>Vult de iCal-link in (veld met id "ical-url").</summary>
        public ProfilePage TypeIcalUrl(string url)
        {
            Type(IcalUrl, url, "iCal-link");
            return this;
        }

        /// <summary>Knop "Koppelen" (data-testid="ical-submit").</summary>
        public ProfilePage Connect()
        {
            Click(ConnectButton, "Koppelen");
            return this;
        }

        /// <summary>Vult de link in en klikt op "Koppelen".</summary>
        public ProfilePage ConnectWith(string url) => TypeIcalUrl(url).Connect();

        public bool IsConnectButtonEnabled =>
            Driver.FindElement(ConnectButton).Enabled;

        /// <summary>The message under the link field, shown when the link is not a web address.</summary>
        public string UrlFieldError => Driver.WaitForElement(By.CssSelector(IcalUrlError)).Text;

        // =========================================================
        // Ontkoppelen
        // =========================================================

        /// <summary>Knop "Ontkoppelen" (data-testid="ical-disconnect"), alleen zichtbaar bij een gekoppelde agenda.</summary>
        public ProfilePage Disconnect()
        {
            Click(TestId("ical-disconnect"), "Ontkoppelen");
            return this;
        }

        /// <summary>Wacht tot de gekoppelde staat zichtbaar is.</summary>
        public ProfilePage WaitUntilConnected()
        {
            Driver.WaitForElement(TestId("ical-disconnect"));
            return this;
        }

        /// <summary>Wacht tot het koppelformulier weer zichtbaar is.</summary>
        public ProfilePage WaitUntilDisconnected()
        {
            Driver.WaitForElement(IcalUrl);
            return this;
        }

        public bool IsConnected => Exists(TestId("ical-disconnect"));

        public bool HasConnectForm => Exists(IcalUrl);

        // =========================================================
        // Meldingen (data-testid="message"): een toast (data-type success/error), of de foutmelding
        // bij het iCal-veld zelf (#ical-url-error, role alert): een ongeldige link of een mislukte koppeling.
        // =========================================================

        private static readonly By AnyMessage = By.CssSelector($"[data-testid='message'], {IcalUrlError}");

        public void WaitForMessage() => Driver.WaitForElement(AnyMessage);

        public void WaitForSuccessMessage() =>
            Driver.WaitForElement(By.CssSelector("[data-testid='message'][data-type='success']"));

        public void WaitForErrorMessage() =>
            Driver.WaitForElement(By.CssSelector(
                "[data-testid='message'][data-type='error'], [data-testid='message'][role='alert'], " + IcalUrlError));

        public bool HasMessage => Exists(AnyMessage);

        public string Message => Driver.TextWhenFilled(AnyMessage) ?? "";

        public bool HasSuccessMessage =>
            Driver.FindElement(AnyMessage).GetAttribute("data-type") == "success";

        public bool HasErrorMessage
        {
            get
            {
                var message = Driver.FindElement(AnyMessage);
                return message.GetAttribute("data-type") == "error" || message.GetAttribute("role") == "alert";
            }
        }
    }
}