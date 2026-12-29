using Server.Models.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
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
    /// Submitting a batch and letting the (fake) insurer answer, against the test database (DEC-01).
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimProcessingTests : DatabaseTestBase
    {
        private ClaimRepository _repository = null!;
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
            _claims = new ClaimService(_repository, TestEncryptionService.Instance);
            _sut = new ClaimProcessingService(_repository, new FakeInsurerClient(), TimeProvider.System,
                NullLogger<ClaimProcessingService>.Instance,
                TestEncryptionService.Instance);

            _patient = await DbContext.Patients.SingleAsync(p => p.Bsn == "111222333", TestContext.CancellationToken);
            _specialist = await DbContext.Specialists.FirstAsync(s => s.Specialism == Specialism.Cardiologie, TestContext.CancellationToken);
            _code = await DbContext.TreatmentCodes.SingleAsync(t => t.Code == "ABC123", TestContext.CancellationToken);

            var staffUser = TestDbInitializer.CreateUser("Sanne", "Medewerker", "sanne.medewerker@test.nl", UserRole.Administratiemedewerker);
            _staff = new AdministrationEmployee { User = staffUser };
            DbContext.Add(_staff);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        /// <summary>Creates a ready claim with one consult line and returns its id.</summary>
        private async Task<int> CreateReadyClaimAsync(string policyNumber)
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
                ClaimLines = [new ClaimLine { Appointment = appointment, SubmittedAmount = _code.Cost }]
            };

            DbContext.Add(claim);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
            return claim.Id;
        }

        private Task<Claim> StoredClaimAsync(int claimId) =>
            DbContext.Claims.AsNoTracking().Include(c => c.ClaimLines).SingleAsync(c => c.Id == claimId, TestContext.CancellationToken);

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

        // AC-DEC-02_2 and AC-DEC-02_3 from submitting to the second answer, against SQL Server.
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
