using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Server.Tests.Utils;

namespace Server.Tests.TestDb.QueryHelpers
{
    /// <summary>
    /// Executes authenticated HTTP requests from inside the active browser session using the
    /// user's <c>sessionStorage</c> JWT token and cookies, and provides helpers to inspect token state.
    /// </summary>
    public static class BrowserApi
    {
        /// <summary>
        /// Sends an HTTP <c>POST</c> request with a JSON-serialized body using <c>fetch</c> in the
        /// current browser context and returns the HTTP status code and response body.
        /// </summary>
        /// <param name="driver">The Selenium WebDriver instance whose origin and session storage are used.</param>
        /// <param name="endpoint">The target API endpoint path relative to the current browser origin.</param>
        /// <param name="requestBody">The payload object to serialize as camelCase JSON.</param>
        /// <returns>
        /// A tuple containing the HTTP status code (or <c>-1</c> if no token is present or a network/script error occurs)
        /// and the raw response text.
        /// </returns>
        public static (long Status, string Body) PostWithResponse(
            IWebDriver driver,
            string endpoint,
            object requestBody)
        {
            var js = (IJavaScriptExecutor)driver;

            var body = System.Text.Json.JsonSerializer.Serialize(
                requestBody,
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web));

            // Origin of the current page (not the full URL), so the call also works from a page such as /afspraken.
            var origin = new Uri(driver.Url).GetLeftPart(UriPartial.Authority);
            var url = $"{origin}/{endpoint.TrimStart('/')}";

            var result = js.ExecuteAsyncScript(@"
                const done = arguments[arguments.length - 1];

                const token = sessionStorage.getItem('jwt_token');

                if (!token) {
                    done(JSON.stringify({
                        status: -1,
                        body: 'Geen JWT-token gevonden in sessionStorage.'
                    }));
                    return;
                }

                fetch(arguments[1], {
                    method: 'POST',
                    credentials: 'include',
                    headers: {
                        'Content-Type': 'application/json',
                        'Authorization': 'Bearer ' + token
                    },
                    body: arguments[0]
                })
                .then(async response => {
                    const responseBody = await response.text();

                    done(JSON.stringify({
                        status: response.status,
                        body: responseBody
                    }));
                })
                .catch(error => {
                    done(JSON.stringify({
                        status: -1,
                        body: error.toString()
                    }));
                });
            ", body, url);

            using var json = System.Text.Json.JsonDocument.Parse(
                Convert.ToString(result)!);

            return (
                json.RootElement.GetProperty("status").GetInt64(),
                json.RootElement.GetProperty("body").GetString() ?? ""
            );
        }

        /// <summary>
        /// Sends an HTTP <c>GET</c> request using <c>fetch</c> in the current browser context with the
        /// stored bearer token and returns the HTTP status code and response body.
        /// </summary>
        /// <param name="driver">The Selenium WebDriver instance whose origin and session storage are used.</param>
        /// <param name="endpoint">The target API endpoint path relative to the current browser origin.</param>
        /// <returns>
        /// A tuple containing the HTTP status code (or <c>-1</c> if no token is present or a network/script error occurs)
        /// and the raw response text.
        /// </returns>
        public static (long Status, string Body) GetWithResponse(
            IWebDriver driver,
            string endpoint)
        {
            var js = (IJavaScriptExecutor)driver;

            var origin = new Uri(driver.Url).GetLeftPart(UriPartial.Authority);
            var url = $"{origin}/{endpoint.TrimStart('/')}";

            var result = js.ExecuteAsyncScript(@"
                const done = arguments[arguments.length - 1];

                const token = sessionStorage.getItem('jwt_token');

                if (!token) {
                    done(JSON.stringify({
                        status: -1,
                        body: 'Geen JWT-token gevonden in sessionStorage.'
                    }));
                    return;
                }

                fetch(arguments[0], {
                    method: 'GET',
                    credentials: 'include',
                    headers: {
                        'Authorization': 'Bearer ' + token
                    }
                })
                .then(async response => {
                    const responseBody = await response.text();

                    done(JSON.stringify({
                        status: response.status,
                        body: responseBody
                    }));
                })
                .catch(error => {
                    done(JSON.stringify({
                        status: -1,
                        body: error.toString()
                    }));
                });
            ", url);

            using var json = System.Text.Json.JsonDocument.Parse(
                Convert.ToString(result)!);

            return (
                json.RootElement.GetProperty("status").GetInt64(),
                json.RootElement.GetProperty("body").GetString() ?? ""
            );
        }

        /// <summary>
        /// Reads the JWT token stored in the browser's <c>sessionStorage</c> under <c>jwt_token</c>.
        /// </summary>
        /// <param name="driver">The Selenium WebDriver instance to query.</param>
        /// <returns>The stored JWT token string, or <c>null</c> if none is present.</returns>
        public static string? GetStoredToken(IWebDriver driver)
        {
            return ((IJavaScriptExecutor)driver).ExecuteScript(
                "return sessionStorage.getItem('jwt_token');") as string;
        }
    }

    /// <summary>
    /// Creates additional configured Chrome WebDriver instances for multi-browser end-to-end test scenarios.
    /// </summary>
    public static class ExtraBrowser
    {
        /// <summary>
        /// Starts a new <see cref="ChromeDriver"/> configured for end-to-end testing (accepting insecure
        /// certificates, bypassing proxy, using a 1920x1080 viewport, and respecting <see cref="TestSettings.Headless"/>).
        /// </summary>
        /// <returns>A newly started <see cref="IWebDriver"/> instance.</returns>
        public static IWebDriver Start()
        {
            var options = new ChromeOptions { AcceptInsecureCertificates = true };
            options.AddArgument("--no-proxy-server");
            options.AddArgument("--window-size=1920,1080");
            if (TestSettings.Headless) options.AddArgument("--headless=new");
            return new ChromeDriver(options);
        }
    }
}
