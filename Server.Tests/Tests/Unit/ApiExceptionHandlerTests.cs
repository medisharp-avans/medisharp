using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Server.Exceptions;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// The central exception handler turns service exceptions into the same HTTP answers as the old try/catch blocks.
    /// </summary>
    [TestClass]
    public class ApiExceptionHandlerTests : TestBase
    {
        public static IEnumerable<object[]> Cases =>
        [
            [new ArgumentException("Starttijd ligt in het verleden."), StatusCodes.Status400BadRequest],
            [new ArgumentNullException("dto", "Vul alles in."), StatusCodes.Status400BadRequest],
            [new KeyNotFoundException("De patiënt bestaat niet."), StatusCodes.Status404NotFound],
            [new SlotUnavailableException("Dit tijdslot is al bezet."), StatusCodes.Status409Conflict],
            [new InvalidOperationException("Declaratie 4 is al ingediend."), StatusCodes.Status409Conflict],
        ];

        [TestMethod]
        [DynamicData(nameof(Cases))]
        public void Map_ServiceException_GivesStatusAndMessage(Exception exception, int expectedStatus)
        {
            var (status, _, detail) = ApiExceptionHandler.Map(exception);

            Assert.AreEqual(expectedStatus, status);
            Assert.AreEqual(exception.Message, detail);
        }

        [TestMethod]
        public void Map_EmailDeliveryException_Gives503WithAFixedMessage()
        {
            var (status, _, detail) = ApiExceptionHandler.Map(
                new EmailDeliveryException("SMTP 535 authentication failed"));

            Assert.AreEqual(StatusCodes.Status503ServiceUnavailable, status);
            Assert.AreEqual("De e-mail kon niet worden verstuurd. Probeer het later opnieuw.", detail);
        }

        [TestMethod]
        public void Map_UnexpectedException_Gives500WithAFixedMessage()
        {
            var (status, _, detail) = ApiExceptionHandler.Map(new NullReferenceException("Object reference not set"));

            Assert.AreEqual(StatusCodes.Status500InternalServerError, status);
            Assert.AreEqual("De aanvraag kon niet worden verwerkt. Probeer het later opnieuw.", detail,
                "Internal error messages may not reach the user.");
        }

        [TestMethod]
        public async Task TryHandleAsync_WritesProblemDetailsWithTheMessage()
        {
            var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
            var context = new DefaultHttpContext { RequestServices = services };
            context.Response.Body = new MemoryStream();
            var sut = new ApiExceptionHandler(services.GetRequiredService<IProblemDetailsService>(), NullLogger<ApiExceptionHandler>.Instance);

            var handled = await sut.TryHandleAsync(context, new KeyNotFoundException("De specialist bestaat niet."), CancellationToken.None);

            Assert.IsTrue(handled);
            Assert.AreEqual(StatusCodes.Status404NotFound, context.Response.StatusCode);
            context.Response.Body.Position = 0;
            using var body = await JsonDocument.ParseAsync(context.Response.Body);
            Assert.AreEqual("De specialist bestaat niet.", body.RootElement.GetProperty("detail").GetString());
            Assert.AreEqual(404, body.RootElement.GetProperty("status").GetInt32());
        }
    }
}
