
using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.ErrorPages
{
    /// <summary>Represents a dedicated application error page.</summary>
    public class ErrorPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Title = TestId("error-page-title");
        private static readonly By Message = TestId("error-page-message");

        /// <summary>Returns the error page title.</summary>
        public string TitleText =>
            Driver.WaitForElement(Title).Text;

        /// <summary>Returns the error page message.</summary>
        public string MessageText =>
            Driver.WaitForElement(Message).Text;

        /// <summary>Checks whether the error page is displayed.</summary>
        public bool IsOpen => Exists(Title);
    }
}
