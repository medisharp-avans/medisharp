using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace Server.Tests.Utils
{
    /// <summary>
    /// Creates the Chrome browsers of the end-to-end tests. Every test gets its own new browser with an empty profile.
    /// In headless mode the browser of the next test is already started while the current test runs.
    /// </summary>
    public static class Browser
    {
        private static Task<IWebDriver>? _spare;

        /// <summary>A browser that no test has used before. The caller quits it.</summary>
        public static IWebDriver Take()
        {
            var spare = _spare;
            _spare = null;
            // A spare that failed to start is ignored; Start() then shows the real error
            var driver = spare?.ContinueWith(t => t.IsCompletedSuccessfully ? t.Result : null).Result ?? Start();

            // Not with visible windows: a new window takes the focus away from the running test
            if (TestSettings.Headless)
                _spare = Task.Run(Start);
            return driver;
        }

        /// <summary>Starts a new browser now.</summary>
        public static IWebDriver Start()
        {
            var options = new ChromeOptions { AcceptInsecureCertificates = true };
            // The tests only open localhost, so Chrome does not need to look up proxy settings (saves about a second per browser)
            options.AddArgument("--no-proxy-server");
            // A fixed size instead of maximizing, so the layout is the same on every computer and in headless mode
            options.AddArgument("--window-size=1920,1080");
            if (TestSettings.Headless)
                options.AddArgument("--headless=new");
            // Selenium has no async API, so the browser is started and stopped synchronously
            return new ChromeDriver(options);
        }

        /// <summary>Closes the browser that was started ahead and not used.</summary>
        public static void CloseSpare()
        {
            try
            {
                _spare?.Result.Quit();
            }
            catch (AggregateException e)
            {
                TestLog.Logger.Debug(e, "The spare browser did not start");
            }
            _spare = null;
        }
    }
}
