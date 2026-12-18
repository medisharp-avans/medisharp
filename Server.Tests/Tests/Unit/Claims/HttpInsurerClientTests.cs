using System.Net;
using System.Text;
using System.Text.Json;
using Server.Models.DTO.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Services;
using Server.Services.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Tests.Tests.Unit.Claims
{
    /// <summary>
    /// The real insurer client sends and reads JSON exactly as the insurer API (zorgverzekeraars_api.yaml) describes.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class HttpInsurerClientTests : TestBase
    {
        /// <summary>Records the request and answers with a fixed response, or throws.</summary>
        private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
        {
            public HttpRequestMessage? Request { get; private set; }
            public string? Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
                return respond();
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        private static HttpInsurerClient ClientWith(StubHandler handler) =>
            new(new HttpClient(handler) { BaseAddress = new Uri("https://api.zorgverzekeraar.nl/v1/") });

        [TestMethod]
        public async Task SubmitAsync_PostsTheFieldsOfTheApiToDeclaraties()
        {
            var handler = new StubHandler(() => Json(HttpStatusCode.OK,
                """{"polisnummer":"ABC123456","behandelcode":"FYSIO001","bedrag_ingediend":75.00,"bedrag_vergoed":50.00,"reden":"polisvoorwaarde"}"""));

            await ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75.00m));

            Assert.AreEqual(HttpMethod.Post, handler.Request!.Method);
            Assert.AreEqual("https://api.zorgverzekeraar.nl/v1/declaraties", handler.Request.RequestUri!.ToString());
            using var body = JsonDocument.Parse(handler.Body!);
            var fields = body.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
            CollectionAssert.AreEqual(new[] { "bedrag", "behandelcode", "polisnummer" }, fields);
            Assert.AreEqual("ABC123456", body.RootElement.GetProperty("polisnummer").GetString());
            Assert.AreEqual("FYSIO001", body.RootElement.GetProperty("behandelcode").GetString());
            Assert.AreEqual(75.00m, body.RootElement.GetProperty("bedrag").GetDecimal());
        }

        [TestMethod]
        public async Task SubmitAsync_ReadsTheAnswer()
        {
            var handler = new StubHandler(() => Json(HttpStatusCode.OK,
                """{"polisnummer":"ABC123456","behandelcode":"FYSIO001","bedrag_ingediend":75.00,"bedrag_vergoed":50.00,"reden":"polisvoorwaarde"}"""));

            var answer = await ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75.00m));

            Assert.AreEqual(new InsurerClaimResponseDTO("ABC123456", "FYSIO001", 75.00m, 50.00m, RejectionReason.PolicyCondition), answer);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.InternalServerError)]
        public async Task SubmitAsync_ErrorStatus_ThrowsWithTheStatus(HttpStatusCode status)
        {
            var handler = new StubHandler(() => new HttpResponseMessage(status));

            var ex = await Assert.ThrowsAsync<InsurerException>(() => ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75m)));

            Assert.AreEqual(status, ex.StatusCode);
        }

        [TestMethod]
        [DataRow("polisvoorwaarde", RejectionReason.PolicyCondition)]
        [DataRow("maximum bereikt", RejectionReason.MaximumReached)]
        [DataRow("polisnummer ongeldig", RejectionReason.InvalidPolicyNumber)]
        public async Task SubmitAsync_ReadsEveryReasonOfTheApi(string reden, RejectionReason expected)
        {
            var handler = new StubHandler(() => Json(HttpStatusCode.OK,
                $$"""{"polisnummer":"ABC123456","behandelcode":"FYSIO001","bedrag_ingediend":75,"bedrag_vergoed":0,"reden":"{{reden}}"}"""));

            var answer = await ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75m));

            Assert.AreEqual(expected, answer.Reason);
        }

        [TestMethod]
        public async Task SubmitAsync_FullyReimbursedWithoutReason_ReadsNoReason()
        {
            var handler = new StubHandler(() => Json(HttpStatusCode.OK,
                """{"polisnummer":"ABC123456","behandelcode":"FYSIO001","bedrag_ingediend":75,"bedrag_vergoed":75}"""));

            var answer = await ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75m));

            Assert.IsNull(answer.Reason);
        }

        [TestMethod]
        public async Task SubmitAsync_UnknownReason_ThrowsSoTheLineStaysPending()
        {
            var handler = new StubHandler(() => Json(HttpStatusCode.OK,
                """{"polisnummer":"ABC123456","behandelcode":"FYSIO001","bedrag_ingediend":75,"bedrag_vergoed":0,"reden":"onbekend"}"""));

            var ex = await Assert.ThrowsAsync<InsurerException>(() => ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75m)));

            Assert.IsNull(ex.StatusCode);
        }

        [TestMethod]
        public async Task SubmitAsync_Unreachable_ThrowsWithoutStatus()
        {
            var handler = new StubHandler(() => throw new HttpRequestException("No such host is known."));

            var ex = await Assert.ThrowsAsync<InsurerException>(() => ClientWith(handler).SubmitAsync(new("ABC123456", "FYSIO001", 75m)));

            Assert.IsNull(ex.StatusCode);
        }
    }
}
