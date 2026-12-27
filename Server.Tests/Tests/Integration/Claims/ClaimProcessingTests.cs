using Server.Models.Claims;
using Microsoft.EntityFrameworkCore;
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
    /// Submitting a batch and letting the (fake) insurer answer, against the test database (DEC-01).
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

        private ClaimProcessingService ProcessorWithReimbursement(decimal reimbursedAmount)
        {
            var insurer = new Mock<IInsurerClient>();
            insurer.Setup(client => client.SubmitAsync(It.IsAny<InsurerClaimRequestDTO>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((InsurerClaimRequestDTO request, CancellationToken _) =>
                    new InsurerClaimResponseDTO(request.PolicyNumber, request.TreatmentCode, request.Amount,
                        reimbursedAmount, null));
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
    }
}
