using Server.Models.Claims;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Server.Extensions;
using Server.Repositories;
using Server.Repositories.Claims;
using Server.Services;
using Server.Services.Claims;
using Server.Services.Interfaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.Claims
{
    /// <summary>
    /// Submitting a batch and letting the (fake) insurer answer, against the test database.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimProcessingTests : DatabaseTestBase
    {
        private ClaimRepository _repository = null!;
        private ConfigurationManager _configuration = null!;
        private ClaimService _claims = null!;
        private ClaimProcessingService _sut = null!;
        private Patient _patient = null!;
        private Specialist _specialist = null!;
        private TreatmentCode _code = null!;
        private AdministrationEmployee _staff = null!;
        private int _appointmentNumber;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public async Task CreateSut()
        {
            _repository = new ClaimRepository(DbContext, TestEncryptionService.Instance);
            _configuration = new ConfigurationManager
            {
                [$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = "true"
            };
            _claims = new ClaimService(_repository, TestEncryptionService.Instance, _configuration);
            _sut = CreateProcessor(new FakeInsurerClient());

            _patient = await DbContext.Patients.SingleAsync(p => p.Bsn == "111222333", TestContext.CancellationToken);
            _specialist = await DbContext.Specialists.FirstAsync(s => s.Specialism == Specialism.Cardiologie, TestContext.CancellationToken);
            _code = await DbContext.TreatmentCodes.SingleAsync(t => t.Code == "ABC123", TestContext.CancellationToken);

            var staffUser = TestDbInitializer.CreateUser("Sanne", "Medewerker", "sanne.medewerker@test.nl", UserRole.Administratiemedewerker);
            _staff = new AdministrationEmployee { User = staffUser };
            DbContext.Add(_staff);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        /// <summary>Creates a ready claim with one consult line and returns its id.</summary>
        private async Task<int> CreateReadyClaimAsync(string policyNumber, decimal? submittedAmount = null)
        {
            var start = new DateTime(2026, 10, 1, 8, 0, 0).AddHours(_appointmentNumber++);
            var appointment = new Appointment
            {
                Patient = _patient,
                Specialist = _specialist,
                StartTime = start,
                EndTime = start.AddMinutes(_code.DurationInQuarters * 15),
                Status = AppointmentStatus.Voltooid,
                TreatmentCode = _code.Code
            };

            var claim = new Claim
            {
                Patient = _patient,
                EncryptedPolicyNumber = TestEncryptionService.Instance.Encrypt(policyNumber, "ClaimPolicyNumbers"),
                Status = ClaimStatus.ReadyToSend,
                ReviewedBy = _staff,
                ClaimLines = [new ClaimLine { Appointment = appointment, SubmittedAmount = submittedAmount ?? _code.Cost }]
            };

            DbContext.Add(claim);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
            return claim.Id;
        }

        private Task<Claim> StoredClaimAsync(int claimId) =>
            DbContext.Claims.AsNoTracking().Include(c => c.ClaimLines).SingleAsync(c => c.Id == claimId, TestContext.CancellationToken);

        private ClaimProcessingService CreateProcessor(IInsurerClient insurer) =>
            new(_repository, insurer, TimeProvider.System, NullLogger<ClaimProcessingService>.Instance,
                TestEncryptionService.Instance, _claims);

        private ClaimProcessingService ProcessorWithReimbursement(decimal reimbursedAmount, RejectionReason? reason = null)
        {
            var insurer = new Mock<IInsurerClient>();
            insurer.Setup(client => client.SubmitAsync(It.IsAny<InsurerClaimRequestDTO>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((InsurerClaimRequestDTO request, CancellationToken _) =>
                    new InsurerClaimResponseDTO(request.PolicyNumber, request.TreatmentCode, request.Amount,
                        reimbursedAmount, reason));
            return CreateProcessor(insurer.Object);
        }

        [TestMethod]
        public async Task Process_SubmittedBatch_StoresTheAnswersAndProcessesTheClaims()
        {
            var valid = await CreateReadyClaimAsync("ABC123456");
            var invalid = await CreateReadyClaimAsync("POLIS-ONGELDIG");
            await _claims.SubmitBatchAsync([valid, invalid], _staff.UserId);

            var answered = await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            Assert.AreEqual(2, answered);
            var validClaim = await StoredClaimAsync(valid);
            Assert.AreEqual(ClaimStatus.Processed, validClaim.Status);
            Assert.AreNotEqual(ClaimLineStatus.Pending, validClaim.ClaimLines.Single().Status);
            Assert.IsNotNull(validClaim.ClaimLines.Single().ReimbursedAmount);

            var invalidLine = (await StoredClaimAsync(invalid)).ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.Rejected, invalidLine.Status);
            Assert.AreEqual(0m, invalidLine.ReimbursedAmount);
            Assert.AreEqual(RejectionReason.InvalidPolicyNumber, invalidLine.RejectionReason);
            Assert.IsFalse(await DbContext.InvoiceLines.AnyAsync(
                line => line.AppointmentId == invalidLine.AppointmentId, TestContext.CancellationToken));
        }

        [TestMethod]
        [TestCategory("AC-DEC-04_4")]
        public async Task Process_PartlyReimbursed_PreparesOneDraftForTheDifference()
        {
            var cancellationToken = TestContext.CancellationToken;
            var claimId = await CreateReadyClaimAsync("ABC123456", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);
            var processor = ProcessorWithReimbursement(90m);

            Assert.AreEqual(1, await processor.ProcessAwaitingLinesAsync(cancellationToken));
            Assert.AreEqual(0, await processor.ProcessAwaitingLinesAsync(cancellationToken));

            var claim = await StoredClaimAsync(claimId);
            var claimLine = claim.ClaimLines.Single();
            Assert.AreEqual(ClaimStatus.Processed, claim.Status);
            Assert.AreEqual(ClaimLineStatus.PartiallyReimbursed, claimLine.Status);
            Assert.AreEqual(150m, claimLine.SubmittedAmount);
            Assert.AreEqual(90m, claimLine.ReimbursedAmount);

            var invoiceLines = await DbContext.InvoiceLines.AsNoTracking().Include(line => line.Invoice)
                .Where(line => line.AppointmentId == claimLine.AppointmentId).ToListAsync(cancellationToken);
            Assert.HasCount(1, invoiceLines);
            var invoiceLine = invoiceLines.Single();
            Assert.AreEqual(60m, invoiceLine.Amount);
            Assert.AreEqual(InvoiceStatus.Draft, invoiceLine.Invoice.Status);
            Assert.AreEqual(InvoiceReason.NotReimbursed, invoiceLine.Invoice.Reason);
            Assert.IsNull(invoiceLine.Invoice.InvoiceNumber);
            Assert.IsNull(invoiceLine.Invoice.DueDate);
            Assert.IsFalse(await DbContext.EmailMessages.AnyAsync(
                message => message.InvoiceId == invoiceLine.InvoiceId, cancellationToken));
        }

        [TestMethod]
        [TestCategory("AC-DEC-04_4")]
        public async Task Process_FullyReimbursed_DoesNotPrepareAnInvoice()
        {
            var cancellationToken = TestContext.CancellationToken;
            var claimId = await CreateReadyClaimAsync("ABC123456", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);

            Assert.AreEqual(1, await ProcessorWithReimbursement(150m).ProcessAwaitingLinesAsync(cancellationToken));

            var claimLine = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.Reimbursed, claimLine.Status);
            Assert.IsFalse(await DbContext.Invoices.AnyAsync(cancellationToken));
        }

        [TestMethod]
        [TestCategory("AC-DEC-04_4")]
        public async Task Process_PartlyReimbursed_WithInvoicingDisabled_DoesNotPrepareAnInvoice()
        {
            _configuration[$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = "false";
            var cancellationToken = TestContext.CancellationToken;
            var claimId = await CreateReadyClaimAsync("ABC123456", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);

            Assert.AreEqual(1, await ProcessorWithReimbursement(90m).ProcessAwaitingLinesAsync(cancellationToken));

            var claimLine = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.PartiallyReimbursed, claimLine.Status);
            Assert.AreEqual(90m, claimLine.ReimbursedAmount);
            Assert.IsFalse(await DbContext.Invoices.AnyAsync(cancellationToken));
        }

        [TestMethod]
        public async Task Process_ClaimNotSubmitted_IsNotSent()
        {
            var notSubmitted = await CreateReadyClaimAsync("ABC123456");

            var answered = await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            Assert.AreEqual(0, answered);
            var claim = await StoredClaimAsync(notSubmitted);
            Assert.AreEqual(ClaimStatus.ReadyToSend, claim.Status);
            Assert.IsNull(claim.ClaimLines.Single().ReimbursedAmount);
        }

        [TestMethod]
        public async Task Process_SecondRun_SendsNothingAgain()
        {
            var id = await CreateReadyClaimAsync("ABC123456");
            await _claims.SubmitBatchAsync([id], _staff.UserId);
            await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            var answeredAgain = await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            Assert.AreEqual(0, answeredAgain);
        }

        private async Task<ClaimOutcome?> OutcomeOfAsync(int claimId, ClaimOutcome? filter = null)
        {
            var (items, _) = await _repository.GetOverviewPageAsync(new PagedQuery(), outcome: filter);
            return items.SingleOrDefault(i => i.Id == claimId)?.Outcome;
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        [TestCategory("DEC-04")]
        [DataRow(0, 90, 60)]
        [DataRow(0, 150, 0)]
        [DataRow(45, 90, 60)]
        [DataRow(45, 150, 0)]
        public async Task Resubmit_CorrectedPolicy_PreparesDraftOnlyForTheFinalDifference(
            int initiallyReimbursed, int reimbursed, int expectedAmount)
        {
            var cancellationToken = TestContext.CancellationToken;
            var claimId = await CreateReadyClaimAsync("POLIS-ONGELDIG", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);

            var firstAnswer = ProcessorWithReimbursement(initiallyReimbursed, RejectionReason.InvalidPolicyNumber);
            Assert.AreEqual(1, await firstAnswer.ProcessAwaitingLinesAsync(cancellationToken));
            var rejected = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.AreEqual(RejectionReason.InvalidPolicyNumber, rejected.RejectionReason);
            Assert.AreEqual((decimal)initiallyReimbursed, rejected.ReimbursedAmount);
            Assert.IsTrue((await _claims.GetDetailsAsync(claimId))!.ClaimLines.Single().CanBeCorrected);
            Assert.IsEmpty(await FindInvoiceLinesAsync(rejected.AppointmentId));

            await _claims.ResubmitAsync(claimId, "ABC123456");
            Assert.AreEqual(ClaimLineStatus.Pending, (await StoredClaimAsync(claimId)).ClaimLines.Single().Status);
            Assert.IsEmpty(await FindInvoiceLinesAsync(rejected.AppointmentId));

            var processor = ProcessorWithReimbursement(reimbursed);
            Assert.AreEqual(1, await processor.ProcessAwaitingLinesAsync(cancellationToken));
            Assert.AreEqual(0, await processor.ProcessAwaitingLinesAsync(cancellationToken));
            var settled = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.AreEqual(2, settled.SubmissionCount);
            Assert.AreEqual((decimal)reimbursed, settled.ReimbursedAmount);
            var invoiceLines = await FindInvoiceLinesAsync(settled.AppointmentId);
            if (expectedAmount == 0)
            {
                Assert.IsEmpty(invoiceLines);
                return;
            }

            var line = invoiceLines.Single();
            Assert.AreEqual((decimal)expectedAmount, line.Amount);
            Assert.AreEqual(InvoiceStatus.Draft, line.Invoice.Status);
            Assert.AreEqual(InvoiceReason.NotReimbursed, line.Invoice.Reason);
            Assert.IsFalse(await DbContext.EmailMessages.AnyAsync(message => message.InvoiceId == line.InvoiceId, cancellationToken));
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        [TestCategory("DEC-04")]
        [DataRow(RejectionReason.PolicyCondition)]
        [DataRow(RejectionReason.MaximumReached)]
        public async Task HandleManually_WithZeroReimbursed_DoesNotAutomaticallyPrepareADraft(RejectionReason reason)
        {
            var claimId = await CreateReadyClaimAsync("ABC123456", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);
            await ProcessorWithReimbursement(0m, reason).ProcessAwaitingLinesAsync(TestContext.CancellationToken);
            var line = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.IsEmpty(await FindInvoiceLinesAsync(line.AppointmentId));

            await _claims.HandleManuallyAsync(claimId);

            Assert.AreEqual(ClaimStatus.HandledManually, (await StoredClaimAsync(claimId)).Status);
            Assert.IsEmpty(await FindInvoiceLinesAsync(line.AppointmentId));
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        [TestCategory("DEC-04")]
        [DataRow(RejectionReason.PolicyCondition)]
        [DataRow(RejectionReason.MaximumReached)]
        public async Task PreparePatientInvoice_ConfirmedZeroReimbursement_PreparesOneUnsentDraft(RejectionReason reason)
        {
            var cancellationToken = TestContext.CancellationToken;
            var claimId = await CreateReadyClaimAsync("ABC123456", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);
            await ProcessorWithReimbursement(0m, reason).ProcessAwaitingLinesAsync(cancellationToken);
            var rejected = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.AreEqual(ClaimLineStatus.Rejected, rejected.Status);
            Assert.AreEqual(0m, rejected.ReimbursedAmount);
            Assert.IsEmpty(await FindInvoiceLinesAsync(rejected.AppointmentId));

            await using var api = await StartInvoiceApiAsync();
            using var admin = api.CreateClient(UserRole.Administratiemedewerker, _staff.UserId);
            Assert.IsTrue((await _claims.GetDetailsAsync(claimId))!.ClaimLines.Single().CanPreparePatientInvoice);

            var url = $"/api/claims/lines/{rejected.Id}/prepare-patient-invoice";
            using var stale = await admin.PostAsJsonAsync(url, 149m, cancellationToken);
            Assert.AreEqual(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.IsEmpty(await FindInvoiceLinesAsync(rejected.AppointmentId));

            var responses = await Task.WhenAll(
                admin.PostAsJsonAsync(url, 150m, cancellationToken), admin.PostAsJsonAsync(url, 150m, cancellationToken));
            using var first = responses[0];
            using var second = responses[1];
            Assert.IsTrue(first.IsSuccessStatusCode || second.IsSuccessStatusCode,
                $"Expected a draft, got {(int)first.StatusCode} and {(int)second.StatusCode}.");
            Assert.IsTrue(responses.All(response => response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict));
            var line = (await FindInvoiceLinesAsync(rejected.AppointmentId)).Single();
            Assert.AreEqual(150m, line.Amount);
            Assert.AreEqual(InvoiceStatus.Draft, line.Invoice.Status);
            Assert.AreEqual(InvoiceReason.NotReimbursed, line.Invoice.Reason);
            Assert.IsFalse(await DbContext.EmailMessages.AnyAsync(message => message.InvoiceId == line.InvoiceId, cancellationToken));
            Assert.IsFalse((await _claims.GetDetailsAsync(claimId))!.ClaimLines.Single().CanPreparePatientInvoice);
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        [TestCategory("DEC-04")]
        [DataRow(RejectionReason.InvalidPolicyNumber)]
        [DataRow(RejectionReason.InvalidRequest)]
        [DataRow(null)]
        public async Task PreparePatientInvoice_WithoutEligibleRejectionReason_DoesNotPrepareADraft(RejectionReason? reason)
        {
            var claimId = await CreateReadyClaimAsync("ABC123456", submittedAmount: 150m);
            await _claims.SubmitBatchAsync([claimId], _staff.UserId);
            await ProcessorWithReimbursement(0m, reason).ProcessAwaitingLinesAsync(TestContext.CancellationToken);
            var rejected = (await StoredClaimAsync(claimId)).ClaimLines.Single();
            Assert.AreEqual(reason, rejected.RejectionReason);
            Assert.IsFalse((await _claims.GetDetailsAsync(claimId))!.ClaimLines.Single().CanPreparePatientInvoice);

            await using var api = await StartInvoiceApiAsync();
            using var admin = api.CreateClient(UserRole.Administratiemedewerker, _staff.UserId);
            using var response = await PreparePatientInvoiceAsync(admin, rejected.Id);
            Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
            Assert.IsEmpty(await FindInvoiceLinesAsync(rejected.AppointmentId));
        }

        private Task<List<InvoiceLine>> FindInvoiceLinesAsync(int appointmentId) =>
            DbContext.InvoiceLines.AsNoTracking().Include(line => line.Invoice)
                .Where(line => line.AppointmentId == appointmentId).ToListAsync(TestContext.CancellationToken);

        private static Task<ReferralTestApi> StartInvoiceApiAsync() => ReferralTestApi.StartAsync(settings: new Dictionary<string, string?>
        {
            [$"{FeatureFlags.SectionName}:{Feature.PatientInvoicing}"] = "true",
            [$"{FeatureFlags.SectionName}:{Feature.Claims}"] = "true",
            ["Database:SeedDemoData"] = "false"
        });

        private static Task<HttpResponseMessage> PreparePatientInvoiceAsync(HttpClient client, int claimLineId) =>
            client.PostAsync($"/api/claims/lines/{claimLineId}/prepare-patient-invoice", null);

        // A claim can be corrected once; after a second rejection only manual handling is left.
        [TestMethod]
        [TestCategory("DEC-02")]
        public async Task Resubmit_InvalidPolicyNumber_IsSentAgainOnce_ThenOnlyManualHandlingIsLeft()
        {
            var id = await CreateReadyClaimAsync("POLIS-ONGELDIG");
            Assert.IsNull(await OutcomeOfAsync(id), "Not processed yet, so no outcome.");
            await _claims.SubmitBatchAsync([id], _staff.UserId);
            await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            // Rejected because of the policy number: the employee can correct it.
            Assert.AreEqual(ClaimOutcome.ActionRequired, await OutcomeOfAsync(id));
            Assert.AreEqual(id, (await _repository.GetOverviewPageAsync(new PagedQuery(), outcome: ClaimOutcome.ActionRequired)).Items.Single(i => i.Id == id).Id);
            var details = await _claims.GetDetailsAsync(id);
            Assert.IsTrue(details!.CanResubmit);

            // Still wrong: rejected again, and now it cannot be corrected a second time.
            await _claims.ResubmitAsync(id, "ANDER-ONGELDIG");
            Assert.AreEqual(ClaimStatus.Submitted, (await StoredClaimAsync(id)).Status);
            await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            var line = (await StoredClaimAsync(id)).ClaimLines.Single();
            Assert.AreEqual(2, line.SubmissionCount);
            Assert.AreEqual(ClaimOutcome.Rejected, await OutcomeOfAsync(id));
            details = await _claims.GetDetailsAsync(id);
            Assert.IsFalse(details!.CanResubmit);
            Assert.IsTrue(details.CanHandleManually);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _claims.ResubmitAsync(id, "NOG-EEN-KEER"));

            await _claims.HandleManuallyAsync(id);
            Assert.AreEqual(ClaimStatus.HandledManually, (await StoredClaimAsync(id)).Status);
            Assert.AreEqual(ClaimOutcome.Rejected, await OutcomeOfAsync(id));
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        public async Task Resubmit_CorrectedPolicyNumber_ReachesTheInsurerAgain()
        {
            var id = await CreateReadyClaimAsync("POLIS-ONGELDIG");
            await _claims.SubmitBatchAsync([id], _staff.UserId);
            await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            await _claims.ResubmitAsync(id, "ABC123456");
            Assert.AreEqual(1, await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken));

            var claim = await StoredClaimAsync(id);
            Assert.AreEqual(ClaimStatus.Processed, claim.Status);
            Assert.AreNotEqual(RejectionReason.InvalidPolicyNumber, claim.ClaimLines.Single().RejectionReason);
            Assert.AreNotEqual(ClaimOutcome.ActionRequired, await OutcomeOfAsync(id));
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        public async Task Overview_Outcome_FilterKeepsOnlyClaimsWithThatOutcome()
        {
            var invalid = await CreateReadyClaimAsync("POLIS-ONGELDIG");
            var valid = await CreateReadyClaimAsync("ABC123456");
            await _claims.SubmitBatchAsync([invalid, valid], _staff.UserId);
            await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            var (actionRequired, _) = await _repository.GetOverviewPageAsync(new PagedQuery(), outcome: ClaimOutcome.ActionRequired);

            CollectionAssert.Contains(actionRequired.Select(i => i.Id).ToList(), invalid);
            CollectionAssert.DoesNotContain(actionRequired.Select(i => i.Id).ToList(), valid);
        }

        [TestMethod]
        [TestCategory("DEC-02")]
        public async Task Overview_SortOnOutcome_PutsClaimsThatNeedActionFirstAndUnprocessedLast()
        {
            var unprocessed = await CreateReadyClaimAsync("ABC123456");
            var invalid = await CreateReadyClaimAsync("POLIS-ONGELDIG");
            await _claims.SubmitBatchAsync([invalid], _staff.UserId);
            await _sut.ProcessAwaitingLinesAsync(TestContext.CancellationToken);

            var (ascending, _) = await _repository.GetOverviewPageAsync(new PagedQuery { SortBy = "Outcome" });
            var (descending, _) = await _repository.GetOverviewPageAsync(new PagedQuery { SortBy = "outcome", SortDescending = true });

            var ids = ascending.Select(i => i.Id).ToList();
            Assert.IsTrue(ids.IndexOf(invalid) < ids.IndexOf(unprocessed));
            var reversed = descending.Select(i => i.Id).ToList();
            Assert.IsTrue(reversed.IndexOf(unprocessed) < reversed.IndexOf(invalid));
        }
    }
}
