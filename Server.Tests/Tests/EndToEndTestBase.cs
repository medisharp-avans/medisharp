using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.Tests
{
    /// <summary>
    /// Base of end-to-end tests: a fresh test database, the API and client running, and a new Chrome browser per test.
    /// </summary>
    public abstract class EndToEndTestBase : DatabaseTestBase
    {
        private string? _failureScreenshot;

        /// <summary>The Chrome browser of this test.</summary>
        protected IWebDriver Driver { get; private set; } = null!;

        /// <summary>Makes sure the API and client run, then gives the test a new Chrome browser.</summary>
        [TestInitialize]
        public async Task StartBrowserAsync()
        {
            // Starts the API and client once for the whole test run, after the first database reset
            await AppServer.EnsureStartedAsync();

            Driver = Browser.Take();
        }

        /// <summary>
        /// Takes a screenshot when the test failed and closes the browser.
        /// MSTest runs this cleanup before the one of TestBase, so the screenshot is taken while the browser is still open.
        /// </summary>
        [TestCleanup]
        public void StopBrowser()
        {
            if (Driver != null && TestContext.CurrentTestOutcome != UnitTestOutcome.Passed)
                _failureScreenshot = TestLog.FailureScreenshot(Driver, TestContext.TestName!);

            Driver?.Quit();
            Driver?.Dispose();
        }

        /// <inheritdoc />
        protected override string? GetFailureEvidence() => _failureScreenshot;
    }
}
