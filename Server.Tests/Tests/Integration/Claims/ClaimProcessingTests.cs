using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenQA.Selenium.DevTools.V155.Browser;
using Server.Models;
using Server.Models.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories;
using Server.Repositories.Claims;
using Server.Services;
using Server.Services.Claims;
using Server.Services.InterFaces;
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
            var repository = new ClaimRepository(DbContext, TestEncryptionService.Instance);
            _claims = new ClaimService(repository, TestEncryptionService.Instance);
            _sut = new ClaimProcessingService(repository, new FakeInsurerClient(), TimeProvider.System,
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
                Referral = new Referral
                {
                    Patient = _patient,
                    GeneralPractitionerId = _patient.GeneralPractitionerId!.Value,
                    Specialism = _code.Specialism,
                    Reason = "Controle",
                    Urgency = ReferralUrgency.Regulier,
                    TreatmentCode = _code.Code,
                    Status = "Gepland",
                    CreatedAt = new DateTime(2026, 9, 1, 9, 0, 0)
                }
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
    }
}
