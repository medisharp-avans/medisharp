using Referral = Server.Models.Intake.Referral;
using Server.Models.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Data;
using Server.Repositories;
using Server.Repositories.InterFaces;
using Server.Models;
using Server.Tests.Fixtures;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Server.Tests.Tests.Integration
{
    [TestClass]
    [TestCategory("Integration")]
    public class CreateReferralApiTests
    {
        [TestMethod]
        public async Task PostPersistsSelectedDataAndReturnsOnlyAConfirmation()
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            var request = new ReferralRequests().Valid();

            using var response = await client.PostAsJsonAsync("/api/referrals", request);

            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<CreatedReferralResponse>();
            Assert.IsNotNull(result);
            Assert.AreEqual("Open", result.Status);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            CollectionAssert.AreEquivalent(new[] { "id", "status", "createdAtUtc" },
                json.RootElement.EnumerateObject().Select(property => property.Name).ToArray());

            // Use a fresh context so this proves persistence, not just EF tracking.
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ReferralDbContext>();
            var saved = await context.Referrals.AsNoTracking().SingleAsync();
            Assert.AreEqual(result.Id, saved.Id);
            Assert.AreEqual(ReferralStatus.Open, saved.Status);
            Assert.AreEqual(result.CreatedAtUtc, saved.CreatedAtUtc);
            Assert.AreEqual(request.Bsn, saved.Bsn);
            Assert.AreEqual(request.FormatPatientName(), saved.PatientName);
            Assert.AreEqual(request.PatientFirstName, saved.PatientFirstName);
            Assert.AreEqual(request.PatientNamePrefix, saved.PatientNamePrefix);
            Assert.AreEqual(request.PatientLastName, saved.PatientLastName);
            Assert.AreEqual(request.PatientPostalCode, saved.PatientPostalCode);
            Assert.AreEqual(request.PatientHouseNumber, saved.PatientHouseNumber);
            Assert.AreEqual(request.PatientPhoneNumber, saved.PatientPhoneNumber);
            Assert.AreEqual(request.PatientEmailAddress, saved.PatientEmailAddress);
            Assert.AreEqual(request.Specialty, saved.Specialty);
            Assert.AreEqual(request.TreatmentCode, saved.TreatmentCode);
            Assert.AreEqual(request.ReasonForReferral, saved.ReasonForReferral);
            Assert.AreEqual(request.ClinicalQuestion, saved.ClinicalQuestion);
            Assert.AreEqual(request.Medication, saved.Medication);
            Assert.AreEqual(request.MedicalInformation, saved.MedicalInformation);
            Assert.AreEqual(request.Allergies, saved.Allergies);
            Assert.AreEqual(request.Urgency, saved.Urgency);
            Assert.AreEqual(0, await context.ReferralAttachments.CountAsync());
        }

        [TestMethod]
        [DataRow("bsn", "Vul het BSN in")]
        [DataRow("specialty", "Kies een specialisme")]
        [DataRow("treatmentCode", "Kies een behandelcode")]
        public async Task MissingNullEmptyAndWhitespaceFieldsReturnExactErrorWithoutSaving(
            string field, string message)
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);

            foreach (var variant in new[] { "missing", "null", "empty", "whitespace" })
            {
                var json = ValidJson();
                if (variant == "missing")
                {
                    json.Remove(field);
                }
                else
                {
                    json[field] = variant switch { "null" => null, "empty" => "", _ => " \t\r\n" };
                }

                using var response = await client.PostAsJsonAsync("/api/referrals", json);
                Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, variant);
                var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
                Assert.IsNotNull(problem);
                CollectionAssert.AreEqual(new[] { message }, problem.Errors[field], variant);
                Assert.AreEqual(0, await CountReferralsAsync(factory), variant);
            }

            using var corrected = await client.PostAsJsonAsync("/api/referrals", new ReferralRequests().Valid());
            Assert.AreEqual(HttpStatusCode.Created, corrected.StatusCode);
            Assert.AreEqual(1, await CountReferralsAsync(factory));
        }

        [TestMethod]
        [DataRow("1234")]
        [DataRow("01234567A")]
        public async Task RejectsAnInvalidBsnFormatWithoutSaving(string bsn)
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            var request = new ReferralRequests().Valid();
            request.Bsn = bsn;

            using var response = await client.PostAsJsonAsync("/api/referrals", request);

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.AreEqual(0, await CountReferralsAsync(factory));
        }

        [TestMethod]
        public async Task RejectsAnInvalidPostalCodeAndStoresCorrectedCodeInStandardFormat()
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            var request = new ReferralRequests().Valid();
            request.PatientPostalCode = "t";

            using var invalid = await client.PostAsJsonAsync("/api/referrals", request);
            Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
            var problem = await invalid.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            Assert.IsTrue(problem?.Errors.ContainsKey("patientPostalCode") == true);
            Assert.AreEqual(0, await CountReferralsAsync(factory));

            request.PatientPostalCode = "1234ab";
            using var corrected = await client.PostAsJsonAsync("/api/referrals", request);
            Assert.AreEqual(HttpStatusCode.Created, corrected.StatusCode);

            using var scope = factory.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<ReferralDbContext>();
            Assert.AreEqual("1234 AB", (await database.Referrals.SingleAsync()).PatientPostalCode);
            Assert.AreEqual("1234 AB", (await database.Patients.SingleAsync()).PostalCode);
        }

        [TestMethod]
        [DataRow("dossier")]
        [DataRow("status")]
        [DataRow("id")]
        [DataRow("createdAtUtc")]
        [DataRow("appointmentId")]
        [DataRow("timeSlot")]
        [DataRow("storageKey")]
        [DataRow("attachments")]
        public async Task ExtraFieldsAreRejectedWithoutSavingOrEchoingTheirContents(string field)
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            const string excludedData = "NIET-MEESTUREN-AFS-01a";
            var json = ValidJson();
            json[field] = excludedData;

            using var response = await client.PostAsJsonAsync("/api/referrals", json);

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.IsFalse((await response.Content.ReadAsStringAsync()).Contains(excludedData));
            Assert.AreEqual(0, await CountReferralsAsync(factory));
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("null")]
        [DataRow("{\"bsn\":")]
        [DataRow("{\"urgency\":\"NIET-MEESTUREN-AFS-01a\"}")]
        public async Task InvalidRequestBodyIsRejectedWithoutSaving(string body)
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");

            using var response = await client.PostAsync("/api/referrals", content);

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.IsFalse((await response.Content.ReadAsStringAsync()).Contains("NIET-MEESTUREN-AFS-01a"));
            Assert.AreEqual(0, await CountReferralsAsync(factory));
        }

        [TestMethod]
        public async Task OverlongValuesReturnValidationErrorsInsteadOfDatabaseErrors()
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            var request = new ReferralRequests().Valid();
            request.Bsn = new string('1', 10);
            request.PatientLastName = new string('x', 201);
            request.TreatmentCode = new string('x', 51);

            using var response = await client.PostAsJsonAsync("/api/referrals", request);

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            Assert.IsNotNull(problem);
            CollectionAssert.AreEquivalent(new[] { "bsn", "patientLastName", "treatmentCode" }, problem.Errors.Keys.ToArray());
            Assert.AreEqual(0, await CountReferralsAsync(factory));
        }

        [TestMethod]
        [DataRow("application/json")]
        [DataRow("text/html")]
        public async Task StorageFailureReturnsSafeProblemWithoutLoggingPatientValues(string acceptedContentType)
        {
            using var logs = new CapturedLogs();
            using var databaseFactory = new ReferralApiFactory();
            using var factory = databaseFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(logs));
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IReferralIntakeRepository>();
                    services.AddScoped<IReferralIntakeRepository, FailingReferralIntakeRepository>();
                });
            });
            using var client = ReferralApiFactory.CreateClientAs(factory);
            client.DefaultRequestHeaders.Accept.ParseAdd(acceptedContentType);
            var request = new ReferralRequests().Valid();

            using var response = await client.PostAsJsonAsync("/api/referrals", request);

            Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var body = await response.Content.ReadAsStringAsync();
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.IsNotNull(problem);
            Assert.AreEqual(500, problem.Status);
            Assert.AreEqual("Er is iets misgegaan", problem.Title);
            Assert.AreEqual("De aanvraag kon niet worden verwerkt. Probeer het later opnieuw.", problem.Detail);
            Assert.IsTrue(problem.Extensions.ContainsKey("traceId"));
            Assert.IsTrue(logs.Messages.Any(message => message.Contains("An unexpected API error occurred.")));
            foreach (var excluded in new[] { request.Bsn!, request.FormatPatientName(), request.MedicalInformation!,
                "FICTIEVE-INTERNE-DATABASEFOUT", nameof(DbUpdateException) })
            {
                Assert.IsFalse(body.Contains(excluded), "The response must not contain patient or exception details.");
                Assert.IsFalse(logs.Messages.Any(message => message.Contains(excluded)),
                    "Handled errors must not put patient or exception details in logs.");
            }
            Assert.AreEqual(0, await CountReferralsAsync(factory));
        }

        [TestMethod]
        [DataRow("Production")]
        [DataRow("Staging")]
        public async Task CreatingReferralsRequiresAGpAccountInAnyEnvironment(string environment)
        {
            using var factory = new ReferralApiFactory(environment);
            using var anonymous = factory.CreateClient();
            using var client = ReferralApiFactory.CreateClientAs(factory);

            using var denied = await anonymous.PostAsJsonAsync("/api/referrals", new ReferralRequests().Valid());
            Assert.AreEqual(HttpStatusCode.Unauthorized, denied.StatusCode);
            using var response = await client.PostAsJsonAsync("/api/referrals", new ReferralRequests().Valid());

            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            Assert.AreEqual(1, await CountReferralsAsync(factory));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task OptionalPhoneIsStoredAsNull(bool sendBlankPhone)
        {
            using var factory = new ReferralApiFactory();
            using var client = ReferralApiFactory.CreateClientAs(factory);
            var request = ValidJson();
            request.Remove("clinicalQuestion");
            if (sendBlankPhone) request["patientPhoneNumber"] = "   ";
            else request.Remove("patientPhoneNumber");

            using var response = await client.PostAsJsonAsync("/api/referrals", request);
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            using var scope = factory.Services.CreateScope();
            var saved = await scope.ServiceProvider.GetRequiredService<ReferralDbContext>().Referrals.SingleAsync();
            Assert.IsNull(saved.PatientPhoneNumber);
            Assert.AreEqual(string.Empty, saved.ClinicalQuestion);
        }

        private JsonObject ValidJson() => JsonSerializer.SerializeToNode(
            new ReferralRequests().Valid(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject();

        private async Task<int> CountReferralsAsync(WebApplicationFactory<Program> factory)
        {
            using var scope = factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ReferralDbContext>().Referrals.CountAsync();
        }

        // Deliberately include fictional patient values in an exception to exercise the privacy boundary.
        private class FailingReferralIntakeRepository : IReferralIntakeRepository
        {
            public Task<IReadOnlyList<ReferralPatientResponse>> FindPatientsByLastNameAsync(
                string lastName, int offset, CancellationToken cancellationToken) =>
                throw new NotSupportedException();

            public Task<IReadOnlyList<OpenReferralResponse>> GetOpenPageAsync(int page, CancellationToken cancellationToken) =>
                throw new NotSupportedException();

            public Task AddAsync(Referral referral, CancellationToken cancellationToken) =>
                throw new DbUpdateException($"{referral.Bsn} {referral.PatientName} {referral.MedicalInformation}",
                    new InvalidOperationException("FICTIEVE-INTERNE-DATABASEFOUT"));
        }

        // Per-test capture also includes exception text, which ordinary log providers would write.
        private class CapturedLogs : ILoggerProvider
        {
            public ConcurrentQueue<string> Messages { get; } = new();

            public ILogger CreateLogger(string categoryName) => new CapturedLogger(Messages);

            public void Dispose() { }

            private class CapturedLogger(ConcurrentQueue<string> messages) : ILogger
            {
                public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

                public bool IsEnabled(LogLevel logLevel) => true;

                public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
                    Exception? exception, Func<TState, Exception?, string> formatter) =>
                    messages.Enqueue($"{formatter(state, exception)} {exception}");
            }
        }
    }
}
