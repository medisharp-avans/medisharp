using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.AuthPages
{
    /// <summary>
    /// Page model van /audit-trail (PRI-02), alleen voor de systeembeheerder.
    /// Testid's uit AuditTrailView.vue: audit-filter-*, audit-search, audit-table, audit-row,
    /// audit-empty, audit-page, audit-previous en audit-next.
    /// </summary>
    public class AuditTrailPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Table = TestId("audit-table");
        private static readonly By Rows = TestId("audit-row");
        private static readonly By Empty = TestId("audit-empty");
        private static readonly By PageLabel = TestId("audit-page");
        private static readonly By SearchButton = TestId("audit-search");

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

        // BaseInput puts the data-testid on its wrapper, so the input is found inside it (SelectField puts it on the select)
        private static By InputIn(string testId) => By.CssSelector($"[data-testid='{testId}'] input");

        public AuditTrailPage FilterPatient(string text)
        {
            Type(InputIn("audit-filter-patient"), text, "filter Patiënt");
            return this;
        }

        public AuditTrailPage FilterUser(string text)
        {
            Type(InputIn("audit-filter-user"), text, "filter Gebruiker");
            return this;
        }

        /// <summary>Kiest een actie (Inzien, Toevoegen, Wijzigen, Verwijderen) of "" voor alle acties.</summary>
        public AuditTrailPage FilterAction(string action)
        {
            Select(TestId("audit-filter-action"), action, "filter Actie");
            return this;
        }

        /// <summary>Vult de datumvelden "Vanaf" en "Tot en met" (een datuminput accepteert geen getypte tekst in elke locale).</summary>
        public AuditTrailPage FilterPeriod(DateTime? from, DateTime? to)
        {
            SetDate(InputIn("audit-filter-from"), from, "filter Vanaf");
            SetDate(InputIn("audit-filter-to"), to, "filter Tot en met");
            return this;
        }

        /// <summary>Klikt op "Zoeken" en wacht tot het nieuwe resultaat er staat.</summary>
        /// <remarks>Zoek vanuit een getoonde tabel: van "geen regels" naar opnieuw "geen regels" is niet te zien.</remarks>
        public AuditTrailPage Search()
        {
            var oldLabel = PageLabelOrNull;
            Assert.IsNotNull(oldLabel, "Search() verwacht dat er een tabel getoond wordt voordat er gezocht wordt.");
            Click(SearchButton, "Zoeken");
            WaitForNewResult(oldLabel);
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

        /// <summary>Bijvoorbeeld "Pagina 1 van 2 (61 regels)".</summary>
        public string PageText => Driver.FindElement(PageLabel).Text;

        /// <summary>Huidige pagina, aantal pagina's en totaal aantal regels, gelezen uit het paginalabel.</summary>
        public (int Page, int Pages, int Total) Paging
        {
            get
            {
                var match = System.Text.RegularExpressions.Regex.Match(PageText, @"Pagina (\d+) van (\d+) \((\d+) regels\)");
                Assert.IsTrue(match.Success, $"Onverwacht paginalabel: '{PageText}'.");
                return (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));
            }
        }

        public bool IsPreviousEnabled => Driver.FindElement(TestId("audit-previous")).Enabled;

        public bool IsNextEnabled => Driver.FindElement(TestId("audit-next")).Enabled;

        public AuditTrailPage NextPage()
        {
            var expected = Paging.Page + 1;
            Click(TestId("audit-next"), "Volgende");
            WaitForPage(expected);
            return this;
        }

        public AuditTrailPage PreviousPage()
        {
            var expected = Paging.Page - 1;
            Click(TestId("audit-previous"), "Vorige");
            WaitForPage(expected);
            return this;
        }

        // =========================================================
        // Helpers
        // =========================================================

        private string? PageLabelOrNull => Driver.FindElements(PageLabel).FirstOrDefault()?.Text;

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
        /// (AC-PRI-02_3), dus het paginalabel verandert altijd, of de tabel wordt vervangen door "geen regels".
        /// </summary>
        private void WaitForNewResult(string oldLabel)
        {
            new WebDriverWait(Driver, TestSettings.Timeout) { Message = "Het zoekresultaat van de audit trail werd niet ververst." }
                .Until(_ =>
                {
                    try
                    {
                        if (!Driver.FindElement(SearchButton).Enabled) return false; // nog aan het laden
                        if (Exists(Empty)) return true;
                        var label = PageLabelOrNull;
                        return label != null && label != oldLabel;
                    }
                    catch (WebDriverException e) when (e.IsElementGone() || e is NoSuchElementException)
                    {
                        return false;
                    }
                });
        }

        private void WaitForPage(int page) =>
            new WebDriverWait(Driver, TestSettings.Timeout) { Message = $"Pagina {page} van de audit trail werd niet geladen." }
                .Until(_ =>
                {
                    try { return (PageLabelOrNull ?? "").StartsWith($"Pagina {page} van"); }
                    catch (WebDriverException e) when (e.IsElementGone()) { return false; }
                });
    }
}
