using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels
{
    /// <summary>
    /// Base of all page models: what can be done on any page of the client.
    /// Put the elements of one page in its own page model that inherits from this class.
    /// </summary>
    public abstract class BasePage(IWebDriver driver)
    {
        protected IWebDriver Driver { get; } = driver;

        /// <summary>Opens a path of the client, for example "patients".</summary>
        public void Navigate(string path = "")
        {
            TestLog.Step($"Open /{path.TrimStart('/')}");
            Driver.Navigate().GoToUrl($"{TestSettings.ClientUrl}/{path.TrimStart('/')}");
        }

        /// <summary>Turns off the browser's own form validation, to test the validation of the app itself.</summary>
        public void DisableBrowserValidation() =>
            ((IJavaScriptExecutor)Driver).ExecuteScript("document.querySelectorAll('form').forEach(f => f.noValidate = true);");

        /// <summary>True when the browser blocks the form because this required field is empty.</summary>
        public bool IsRequiredFieldEmpty(By field)
        {
            var element = Driver.WaitForElement(field);
            return ((IJavaScriptExecutor)Driver).ExecuteScript("return arguments[0].validity.valueMissing;", element) is true;
        }

        /// <summary>Locator for an element with this data-testid.</summary>
        protected static By TestId(string id) => By.CssSelector($"[data-testid='{id}']");


        /// <summary>Locator for an element with this id.</summary>
        protected static By Id(string Id) => By.Id(Id);

        /// <summary>Locator for all elements whose data-testid starts with this prefix.</summary>
        protected static By TestIdStartsWith(string prefix) => By.CssSelector($"[data-testid^='{prefix}']");

        /// <summary>True when the element is on the page right now (no waiting).</summary>
        protected bool Exists(By by) => Driver.FindElements(by).Count > 0;

        /// <summary>Waits for the element and clicks it.</summary>
        protected void Click(By by, string? description = null)
        {
            TestLog.Step($"Click {description ?? by.ToString()}");
            Driver.WaitForElement(by).Click();
        }

        /// <summary>Waits for the field, clears it and types the text.</summary>
        protected void Type(By by, string text, string? description = null)
        {
            TestLog.Step($"Type '{text}' in {description ?? by.ToString()}");
            var element = Driver.WaitForElement(by);
            element.Clear();
            element.SendKeys(text);
        }

        /// <summary>
        /// Chooses an option in a dropdown (SelectField): opens it and clicks the option with this value.
        /// An empty value is the "all" option.
        /// </summary>
        protected void Select(By by, string value, string? description = null)
        {
            TestLog.Step($"Select '{value}' in {description ?? by.ToString()}");

            var button = Driver.WaitForElement(by);
            var listId = button.GetDomAttribute("aria-controls")
                ?? throw new InvalidOperationException($"{description ?? by.ToString()} is not a dropdown.");

            button.Click();
            new QuickWait(Driver, TimeSpan.FromSeconds(10))
            {
                Message = $"'{value}' did not appear in the options of {description ?? by.ToString()}."
            }.Until(d => d.FindElements(By.CssSelector($"#{listId} [role='option']"))
                          .FirstOrDefault(o => o.Displayed && o.GetDomAttribute("data-value") == value))!.Click();
        }

        /// <summary>
        /// Replaces the text of a searchable select with key presses. Not with Clear(): that sends no input
        /// event, so Vue keeps the old text and puts it back in the field.
        /// </summary>
        protected void TypeInSearch(By by, string text, string? description = null)
        {
            TestLog.Step($"Type '{text}' in {description ?? by.ToString()}");
            var element = Driver.WaitForElement(by);
            element.SendKeys(Keys.Control + "a");
            element.SendKeys(Keys.Delete);
            element.SendKeys(text);
        }

        /// <summary>Types in a searchable select and clicks the suggestion with exactly this value.</summary>
        protected void SelectFromSearch(By by, string text, string? description = null)
        {
            var listId = Driver.WaitForElement(by).GetDomAttribute("aria-controls")
                ?? throw new InvalidOperationException($"{description ?? by.ToString()} is not a searchable select.");

            TypeInSearch(by, text, description);

            // Compared in code, so a value with a quote ("'t Hart") needs no escaping in a selector.
            new QuickWait(Driver, TimeSpan.FromSeconds(10))
            {
                Message = $"'{text}' did not appear in the options of {description ?? by.ToString()}."
            }.Until(d => d.FindElements(By.CssSelector($"#{listId} [role='option']"))
                          .FirstOrDefault(o => o.GetDomAttribute("data-value") == text))!.Click();
        }

        protected void TypeInDatePicker(By by, DateTime dateTime, string? description = null)
        {
            var value = dateTime.ToString("dd-MM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

            TestLog.Step($"Type '{value}' in {description ?? by.ToString()}");

            var element = Driver.WaitForElement(by);
            element.Click();
            element.SendKeys(Keys.Control + "a");
            element.SendKeys(Keys.Delete);
            element.SendKeys(value);
            element.SendKeys(Keys.Enter);

            new QuickWait(Driver, TimeSpan.FromSeconds(5))
            {
                Message = $"The date picker did not accept '{value}' in {description ?? by.ToString()}."
            }.Until(_ => element.GetDomProperty("value") == value);

            // Closes the calendar so it cannot cover the buttons below.
            if (Driver.FindElements(By.CssSelector(".dp__menu")).Count > 0)
                element.SendKeys(Keys.Escape);
        }

        protected void TypeDateTimeLocal(By by, DateTime dateTime, string? description = null)
        {
            var value = dateTime.ToString("yyyy-MM-ddTHH:mm");

            TestLog.Step($"Type '{value}' in {description ?? by.ToString()}");

            var element = Driver.WaitForElement(by);

            ((IJavaScriptExecutor)Driver).ExecuteScript(
                "arguments[0].value = arguments[1];" +
                "arguments[0].dispatchEvent(new Event('input', { bubbles: true }));" +
                "arguments[0].dispatchEvent(new Event('change', { bubbles: true }));",
                element,
                value);
        }

        protected void TypeDate(By by, DateTime date, string? description = null)
        {
            var value = date.ToString("yyyy-MM-dd");

            TestLog.Step($"Type '{value}' in {description ?? by.ToString()}");

            var element = Driver.WaitForElement(by);

            ((IJavaScriptExecutor)Driver).ExecuteScript(
                "arguments[0].value = arguments[1];" +
                "arguments[0].dispatchEvent(new Event('input', { bubbles: true }));" +
                "arguments[0].dispatchEvent(new Event('change', { bubbles: true }));",
                element,
                value);
        }
    }
}
