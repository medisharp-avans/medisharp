using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Server.Tests.Utils
{
    /// <summary>
    /// An explicit wait that checks every 50 ms instead of Selenium's 500 ms, so a test continues
    /// as soon as the page is ready. The conditions and timeouts stay the same.
    /// </summary>
    public class QuickWait : WebDriverWait
    {
        public QuickWait(IWebDriver driver, TimeSpan timeout) : base(driver, timeout) =>
            PollingInterval = TimeSpan.FromMilliseconds(50);
    }
}
