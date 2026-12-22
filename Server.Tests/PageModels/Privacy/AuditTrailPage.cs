using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Privacy
{
    /// <summary>
    /// Page model van /audit-trail (PRI-02), alleen voor de systeembeheerder.
    /// Testid's uit AuditTrailView.vue: audit-search, audit-filter-*, audit-table, audit-row,
    /// audit-empty, audit-count en de testid's van PaginationControls. Zoeken gebeurt automatisch
    /// kort nadat je stopt met typen; er is geen zoekknop.
    /// </summary>
    public class AuditTrailPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Table = TestId("audit-table");
        private static readonly By Rows = TestId("audit-row");
        private static readonly By Empty = TestId("audit-empty");
        private static readonly By CountLabel = TestId("audit-count");
        private static readonly By PageStatus = TestId("pagination-status");

        /// <summary>Eén regel zoals de tabel hem toont.</summary>
        public sealed record Row(string Moment, string User, string Role, string Action, string Entity, string Patient, string Details);

        /// <summary>Opent /audit-trail en wacht tot de eerste pagina geladen is.</summary>
        public AuditTrailPage Open()
        {
            Navigate("audit-trail");
            WaitUntilLoaded();
            return this;
        }

        /// <summary>Wacht tot de tabel of de melding "geen regels" zichtbaar is.</summary>
        public AuditTrailPage WaitUntilLoaded()
        {
            Driver.WaitForElement(By.CssSelector("[data-testid='audit-table'], [data-testid='audit-empty']"));
            return this;
        }

        // =========================================================
        // Filters
        // =========================================================

        // BaseInput puts the data-testid on its wrapper, so the input is found inside it
        // (SearchField and SelectField put it on the input and the select themselves)
        private static By InputIn(string testId) => By.CssSelector($"[data-testid='{testId}'] input");

        private string? _countBeforeFiltering;

        /// <summary>Onthoudt het aantal regels van vóór het eerste filter, want de pagina zoekt al kort na het typen.</summary>
        private void RememberCount() => _countBeforeFiltering ??= CountLabelOrNull;

        public AuditTrailPage FilterPatient(string text)
        {
            RememberCount();
            Type(TestId("audit-filter-patient"), text, "filter Patiënt");
            return this;
        }

        /// <summary>Het vrije zoekveld zoekt ook op gebruiker (naam of e-mailadres).</summary>
        public AuditTrailPage FilterUser(string text)
        {
            RememberCount();
            Type(TestId("audit-search"), text, "zoekveld");
            return this;
        }

        /// <summary>Kiest een actie (Inzien, Toevoegen, Wijzigen, Verwijderen) of "" voor alle acties.</summary>
        public AuditTrailPage FilterAction(string action)
        {
            RememberCount();
            Select(TestId("audit-filter-action"), action, "filter Actie");
            return this;
        }

        /// <summary>Vult de datumvelden "Vanaf" en "Tot en met" (een datuminput accepteert geen getypte tekst in elke locale).</summary>
        public AuditTrailPage FilterPeriod(DateTime? from, DateTime? to)
        {
            RememberCount();
            SetDate(InputIn("audit-filter-from"), from, "filter Vanaf");
            SetDate(InputIn("audit-filter-to"), to, "filter Tot en met");
            return this;
        }

        /// <summary>Wacht tot het resultaat van de ingevulde filters er staat (de pagina zoekt zelf, kort na het typen).</summary>
        /// <remarks>
        /// Vergelijkt met het aantal regels van vóór het eerste filter: van "geen regels" naar opnieuw "geen regels"
        /// is niet te zien, dus vul de filters in vanuit een getoonde tabel.
        /// </remarks>
        public AuditTrailPage Search()
        {
            WaitForNewResult(_countBeforeFiltering);
            _countBeforeFiltering = null;
            return this;
        }

        // =========================================================
        // Resultaat
        // =========================================================

        public bool HasTable => Exists(Table);

        public bool IsEmpty => Exists(Empty);

        public string EmptyMessage => Driver.FindElement(Empty).Text;

        /// <summary>De regels op de huidige pagina, nieuwste eerst.</summary>
        public IReadOnlyList<Row> ReadRows() =>
            Driver.FindElements(Rows).Select(row =>
            {
                var cells = row.FindElements(By.TagName("td")).Select(c => c.Text.Trim()).ToList();
                return new Row(cells[0], cells[1], cells[2], cells[3], cells[4], cells[5], cells[6]);
            }).ToList();

        public int RowCount => Driver.FindElements(Rows).Count;

        /// <summary>Het aantal knoppen, links en invoervelden in de tabelregels (de regels moeten alleen-lezen zijn).</summary>
        public int ControlsInRows =>
            Driver.FindElements(By.CssSelector("[data-testid='audit-row'] :is(button, a, input, select, textarea)")).Count;

        /// <summary>Bijvoorbeeld "Pagina 1 van 4". Alleen zichtbaar bij meer dan één pagina.</summary>
        public string PageText => Driver.FindElement(PageStatus).Text;

        /// <summary>Huidige pagina, aantal pagina's (1 als er geen paginering is) en totaal aantal regels.</summary>
        public (int Page, int Pages, int Total) Paging
        {
            get
            {
                var total = System.Text.RegularExpressions.Regex.Match(Driver.FindElement(CountLabel).Text, @"(\d+) regel");
                Assert.IsTrue(total.Success, $"Onverwacht aantal: '{Driver.FindElement(CountLabel).Text}'.");
                if (!Exists(PageStatus)) return (1, 1, int.Parse(total.Groups[1].Value));

                var match = System.Text.RegularExpressions.Regex.Match(PageText, @"Pagina (\d+) van (\d+)");
                Assert.IsTrue(match.Success, $"Onverwacht paginalabel: '{PageText}'.");
                return (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(total.Groups[1].Value));
            }
        }

        public bool IsPreviousEnabled => Driver.FindElement(TestId("pagination-previous")).Enabled;

        public bool IsNextEnabled => Driver.FindElement(TestId("pagination-next")).Enabled;

        public AuditTrailPage NextPage()
        {
            var expected = Paging.Page + 1;
            Click(TestId("pagination-next"), "Volgende");
            WaitForPage(expected);
            return this;
        }

        public AuditTrailPage PreviousPage()
        {
            var expected = Paging.Page - 1;
            Click(TestId("pagination-previous"), "Vorige");
            WaitForPage(expected);
            return this;
        }

        // =========================================================
        // Helpers
        // =========================================================

        /// <summary>Bijvoorbeeld "61 regels"; null zolang er geen tabel is.</summary>
        private string? CountLabelOrNull => Driver.FindElements(CountLabel).FirstOrDefault()?.Text;

        private void SetDate(By by, DateTime? date, string description)
        {
            var value = date?.ToString("yyyy-MM-dd") ?? "";
            TestLog.Step($"Set '{value}' in {description}");
            var element = Driver.WaitForElement(by);
            ((IJavaScriptExecutor)Driver).ExecuteScript(
                "arguments[0].value = arguments[1];" +
                "arguments[0].dispatchEvent(new Event('input', { bubbles: true }));",
                element, value);
        }

        /// <summary>
        /// Wacht tot het resultaat na een zoekactie ververst is. Elke zoekactie legt zelf een regel vast
        /// (AC-PRI-02_3), dus het aantal regels verandert altijd, of de tabel wordt vervangen door "geen regels".
        /// </summary>
        private void WaitForNewResult(string? oldLabel)
        {
            new QuickWait(Driver, TestSettings.Timeout) { Message = "Het zoekresultaat van de audit trail werd niet ververst." }
                .Until(_ =>
                {
                    try
                    {
                        if (Exists(Table) && Driver.FindElement(Table).GetDomAttribute("aria-busy") == "true") return false; // nog aan het laden
                        if (Exists(Empty)) return true;
                        var label = CountLabelOrNull;
                        return label != null && label != oldLabel;
                    }
                    catch (WebDriverException e) when (e.IsElementGone() || e is NoSuchElementException)
                    {
                        return false;
                    }
                });
        }

        private void WaitForPage(int page) =>
            new QuickWait(Driver, TestSettings.Timeout) { Message = $"Pagina {page} van de audit trail werd niet geladen." }
                .Until(_ =>
                {
                    try { return Exists(PageStatus) && PageText.StartsWith($"Pagina {page} van"); }
                    catch (WebDriverException e) when (e.IsElementGone()) { return false; }
                });
    }
}
