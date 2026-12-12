using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.DTO.Responses.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories;
using Server.Repositories.Claims;
using Server.Services;
using Server.Services.Claims;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;
using System.Text.Json;

namespace Server.Tests.Tests.Integration.Claims
{
    /// <summary>
    /// Integration tests for submitting claims to the insurer (DEC-01), with ClaimService and ClaimRepository
    /// against the test database. Each test has the TC number of document "Testcases - DEC" as category.
    /// The shared base data is used; the claims of each test are created by the helpers below.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimSubmissionTests : DatabaseTestBase
    {
        private const int BatchClaimCount = 25;

        private ClaimService _sut = null!;
        private Patient _patient = null!;
        private Specialist _specialist = null!;
        private TreatmentCode _consultCode = null!;
        private TreatmentCode _secondCode = null!;
        private AdministrationEmployee _staff = null!;
        private int _appointmentNumber;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public async Task CreateSut()
        {
            _sut = new ClaimService(new ClaimRepository(DbContext, TestEncryptionService.Instance), TestEncryptionService.Instance);

            // Base data: Jan Jansen, the cardiologist and the codes ABC123 (€ 100) and DER001 (€ 60).
            _patient = await DbContext.Patients.SingleAsync(p => p.Bsn == "111222333", TestContext.CancellationToken);
            _specialist = await DbContext.Specialists.FirstAsync(s => s.Specialism == Specialism.Cardiologie, TestContext.CancellationToken);
            _consultCode = await DbContext.TreatmentCodes.SingleAsync(t => t.Code == "ABC123", TestContext.CancellationToken);
            _secondCode = await DbContext.TreatmentCodes.SingleAsync(t => t.Code == "DER001", TestContext.CancellationToken);

            // Only the administration may submit claims, and the base data has no administration employee.
            var staffUser = TestDbInitializer.CreateUser("Sanne", "Medewerker", "sanne.medewerker@test.nl", UserRole.Administratiemedewerker);
            _staff = new AdministrationEmployee { User = staffUser };
            DbContext.Add(_staff);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        #region Helpers

        /// <summary>
        /// Creates a completed appointment with its own referral, so it can be claimed once.
        /// </summary>
        private Appointment CreateTreatment(TreatmentCode code)
        {
            var start = new DateTime(2026, 10, 1, 8, 0, 0).AddHours(_appointmentNumber++);

            var appointment = new Appointment
            {
                Patient = _patient,
                Specialist = _specialist,
                StartTime = start,
                EndTime = start.AddMinutes(code.DurationInQuarters * 15),
                Status = AppointmentStatus.Voltooid,
                Referral = new Referral
                {
                    Patient = _patient,
                    GeneralPractitionerId = _patient.GeneralPractitionerId!.Value,
                    Specialism = code.Specialism,
                    Reason = "Pijn op de borst",
                    Questionnaire = "Rookt, vader had hartinfarct",
                    Urgency = ReferralUrgency.Regulier,
                    TreatmentCode = code.Code,
                    Status = "Gepland",
                    CreatedAt = new DateTime(2026, 9, 1, 9, 0, 0)
                }
            };

            DbContext.Add(appointment);
            return appointment;
        }

        /// <summary>
        /// Creates a claim for Jan Jansen with one line per given treatment and returns its id.
        /// </summary>
        private async Task<int> CreateClaimAsync(
            string policyNumber,
            ClaimStatus status = ClaimStatus.ReadyToSend,
            params (TreatmentCode Code, decimal Amount)[] lines)
        {
            var claim = new Claim
            {
                Patient = _patient,
                EncryptedPolicyNumber = TestEncryptionService.Encrypt(DbContext, policyNumber, "ClaimPolicyNumber"),
                Status = status,
                ReviewedBy = status == ClaimStatus.ToReview ? null : _staff,
                CreatedAt = new DateTime(2026, 11, 16, 9, 0, 0),
                LastModifiedAt = new DateTime(2026, 11, 25, 9, 0, 0),
                ClaimLines = [.. lines.Select(l => new ClaimLine { Appointment = CreateTreatment(l.Code), SubmittedAmount = l.Amount })]
            };

            DbContext.Add(claim);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
            return claim.Id;
        }

        /// <summary>
        /// Creates a ready claim with one consult line at the code price.
        /// </summary>
        private Task<int> CreateConsultClaimAsync(string policyNumber, ClaimStatus status = ClaimStatus.ReadyToSend)
        {
            return CreateClaimAsync(policyNumber, status, (_consultCode, _consultCode.Cost));
        }

        /// <summary>
        /// Creates the claims D-01 up to D-25 and returns their ids in that order.
        /// </summary>
        private async Task<int[]> CreateBatchClaimsAsync()
        {
            var ids = new List<int>();
            for (var number = 1; number <= BatchClaimCount; number++)
                ids.Add(await CreateConsultClaimAsync($"D-{number:00}"));
            return [.. ids];
        }

        /// <summary>
        /// The claim as it is stored now, read past the change tracker.
        /// </summary>
        private Task<Claim> StoredClaimAsync(int claimId)
        {
            return DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.Id == claimId, TestContext.CancellationToken);
        }

        private Task<int> BatchCountAsync()
        {
            return DbContext.ClaimBatches.AsNoTracking().CountAsync(TestContext.CancellationToken);
        }

        private async Task<ClaimSubmissionDTO> SubmitOneAsync(int claimId)
        {
            var result = await _sut.SubmitBatchAsync([claimId], _staff.UserId);
            return result.Claims.Single();
        }

        /// <summary>
        /// Checks that a refused submit left the claims and the batches exactly as they were.
        /// </summary>
        private async Task AssertNothingSubmittedAsync(params int[] claimIds)
        {
            Assert.AreEqual(0, await BatchCountAsync(), "No batch may be created.");
            foreach (var id in claimIds)
            {
                var claim = await StoredClaimAsync(id);
                Assert.IsNull(claim.BatchId, $"Claim {claim.EncryptedPolicyNumber} may not be in a batch.");
                Assert.IsNull(claim.SubmittedAt, $"Claim {claim.EncryptedPolicyNumber} may not be submitted.");
                Assert.IsTrue(claim.ClaimLines.All(l => l.SubmissionCount == 0), $"No line of {claim.EncryptedPolicyNumber} may be sent.");
            }
        }

        #endregion

        #region AC-DEC-01_1: one or more treatment codes

        [TestMethod]
        [TestCategory("TC-DEC-01_1_1")]
        public async Task SubmitBatchAsync_ClaimWithTwoTreatments_SendsBothTreatmentCodes()
        {
            // Arrange
            var claimId = await CreateClaimAsync("POLIS-TWEE", ClaimStatus.ReadyToSend,
                (_consultCode, _consultCode.Cost), (_secondCode, _secondCode.Cost));

            // Act
            var sent = await SubmitOneAsync(claimId);

            // Assert
            Assert.AreEqual("POLIS-TWEE", sent.PolicyNumber);
            CollectionAssert.AreEquivalent(new[] { "ABC123", "DER001" }, sent.Lines.Select(l => l.TreatmentCode).ToArray());
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_1_2")]
        public async Task SubmitBatchAsync_ClaimWithOneTreatment_IsSubmitted()
        {
            // Arrange
            var claimId = await CreateConsultClaimAsync("POLIS-EEN");

            // Act
            var sent = await SubmitOneAsync(claimId);

            // Assert
            Assert.AreEqual("ABC123", sent.Lines.Single().TreatmentCode);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_1_3")]
        public async Task SubmitBatchAsync_ClaimWithoutLines_IsRefused()
        {
            // Arrange
            var emptyClaimId = await CreateClaimAsync("POLIS-LEEG");

            // Act + Assert
            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SubmitBatchAsync([emptyClaimId], _staff.UserId));
            await AssertNothingSubmittedAsync(emptyClaimId);
        }

        #endregion

        #region AC-DEC-01_2: fixed amount per treatment code

        [TestMethod]
        [TestCategory("TC-DEC-01_2_1")]
        public async Task SubmitBatchAsync_OneTreatment_SendsTheFixedCodePrice()
        {
            // Arrange
            var claimId = await CreateConsultClaimAsync("POLIS-EEN");

            // Act
            var sent = await SubmitOneAsync(claimId);

            // Assert
            Assert.AreEqual(100.00m, sent.Lines.Single().Amount);
            Assert.AreEqual(100.00m, sent.TotalAmount);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_2_2")]
        public async Task SubmitBatchAsync_TwoTreatments_TotalIsTheSumOfTheCodePrices()
        {
            // Arrange
            var claimId = await CreateClaimAsync("POLIS-TWEE", ClaimStatus.ReadyToSend,
                (_consultCode, _consultCode.Cost), (_secondCode, _secondCode.Cost));

            // Act
            var sent = await SubmitOneAsync(claimId);

            // Assert
            Assert.AreEqual(100.00m, sent.Lines.Single(l => l.TreatmentCode == "ABC123").Amount);
            Assert.AreEqual(60.00m, sent.Lines.Single(l => l.TreatmentCode == "DER001").Amount);
            Assert.AreEqual(160.00m, sent.TotalAmount);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_2_3")]
        public async Task SubmitBatchAsync_DeviatingLineAmount_SendsTheCodePrice()
        {
            // Arrange
            var claimId = await CreateClaimAsync("POLIS-AFWIJKEND", ClaimStatus.ReadyToSend, (_consultCode, 80.00m));

            // Act
            var sent = await SubmitOneAsync(claimId);

            // Assert
            Assert.AreEqual(100.00m, sent.Lines.Single().Amount, "The price of the treatment code leads, not the stored € 80.");
        }

        #endregion

        #region AC-DEC-01_3: only the administration submits

        [TestMethod]
        [TestCategory("TC-DEC-01_3_1")]
        public async Task SubmitBatchAsync_RecordsTheEmployeeWhoSentTheBatch()
        {
            // Arrange
            var claimId = await CreateConsultClaimAsync("POLIS-EEN");

            // Act
            var result = await _sut.SubmitBatchAsync([claimId], _staff.UserId);

            // Assert
            var batch = await DbContext.ClaimBatches.AsNoTracking()
                .Include(b => b.SentBy)
                .SingleAsync(b => b.Id == result.BatchId, TestContext.CancellationToken);
            Assert.AreEqual(_staff.UserId, batch.SentBy.UserId);
        }

        #endregion

        #region AC-DEC-01_4: no medical details

        [TestMethod]
        [TestCategory("TC-DEC-01_4_2")]
        public async Task SubmitBatchAsync_PayloadContainsNoMedicalDetails()
        {
            // Arrange
            var claimId = await CreateClaimAsync("POLIS-TWEE", ClaimStatus.ReadyToSend,
                (_consultCode, _consultCode.Cost), (_secondCode, _secondCode.Cost));

            // Act
            var result = await _sut.SubmitBatchAsync([claimId], _staff.UserId);
            var json = JsonSerializer.Serialize(result);

            // Assert
            foreach (var secret in new[] { "Pijn op de borst", "Rookt", "Consult cardiologie", "111222333", "Teststraat" })
                Assert.DoesNotContain(secret, json, $"The claim sent to the insurer contains \"{secret}\".");
        }

        #endregion

        #region AC-DEC-01_5: claims in batches

        [TestMethod]
        [TestCategory("TC-DEC-01_5_1")]
        public async Task SubmitBatchAsync_TenOfTwentyFive_SendsOnlyTheSelectionInOneBatch()
        {
            // Arrange
            var selected = (await CreateBatchClaimsAsync()).Take(10).ToArray();

            // Act
            var result = await _sut.SubmitBatchAsync(selected, _staff.UserId);

            // Assert
            CollectionAssert.AreEquivalent(selected, result.Claims.Select(c => c.ClaimId).ToArray());
            Assert.AreEqual(1, await BatchCountAsync());
            var inBatch = await DbContext.Claims.AsNoTracking()
                .Where(c => c.BatchId == result.BatchId)
                .Select(c => c.Id)
                .ToArrayAsync(TestContext.CancellationToken);
            CollectionAssert.AreEquivalent(selected, inBatch);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_5_2")]
        public async Task SubmitBatchAsync_EmptySelection_IsRefusedAndChangesNothing()
        {
            // Arrange
            var all = await CreateBatchClaimsAsync();

            // Act + Assert
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.SubmitBatchAsync([], _staff.UserId));
            await AssertNothingSubmittedAsync(all);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_5_3")]
        public async Task SubmitBatchAsync_MoreThanTheMaximumOfTen_IsRefusedAndChangesNothing()
        {
            // Arrange: one more than the maximum agreed with the client
            var all = await CreateBatchClaimsAsync();
            var selected = all.Take(ClaimSubmissionRules.MaxClaimsPerBatch + 1).ToArray();

            // Act + Assert
            var error = await Assert.ThrowsAsync<ArgumentException>(() => _sut.SubmitBatchAsync(selected, _staff.UserId));
            StringAssert.StartsWith(error.Message, "Een batch mag maximaal 10 declaraties bevatten; er zijn er 11 geselecteerd.");
            await AssertNothingSubmittedAsync(all);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_5_4")]
        public async Task SubmitBatchAsync_SelectionWithClaimToReview_IsRefusedAndChangesNothing()
        {
            // Arrange
            var readyId = await CreateConsultClaimAsync("D-01");
            var toReviewId = await CreateConsultClaimAsync("POLIS-CONTROLE", ClaimStatus.ToReview);

            // Act + Assert
            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SubmitBatchAsync([readyId, toReviewId], _staff.UserId));
            await AssertNothingSubmittedAsync(readyId, toReviewId);
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_5_4")]
        public async Task GetOverviewPageAsync_TellsTheClientWhichClaimsMayBeSubmitted()
        {
            // Arrange
            await CreateConsultClaimAsync("D-01");
            await CreateConsultClaimAsync("POLIS-CONTROLE", ClaimStatus.ToReview);
            var submittedId = await CreateConsultClaimAsync("D-02");
            await _sut.SubmitBatchAsync([submittedId], _staff.UserId);

            // Act
            var overview = await _sut.GetOverviewPageAsync(new PagedQuery());
            var blocks = overview.Items.ToDictionary(c => c.PolicyNumber, c => c.SubmitBlock);

            // Assert: the same rule as SubmitBatchAsync
            Assert.IsNull(blocks["D-01"]);
            Assert.AreEqual(ClaimSubmitBlock.NotReadyToSend, blocks["POLIS-CONTROLE"]);
            Assert.AreEqual(ClaimSubmitBlock.AlreadySubmitted, blocks["D-02"]);
        }

        #endregion

        #region AC-DEC-01_6: status of submitted claims

        [TestMethod]
        [TestCategory("TC-DEC-01_6_1")]
        public async Task SubmitBatchAsync_MarksTheSentClaimsAsSubmitted()
        {
            // Arrange
            var selected = (await CreateBatchClaimsAsync()).Take(10).ToArray();

            // Act
            var result = await _sut.SubmitBatchAsync(selected, _staff.UserId);

            // Assert
            foreach (var id in selected)
            {
                var claim = await StoredClaimAsync(id);
                Assert.AreEqual(result.BatchId, claim.BatchId, $"{claim.EncryptedPolicyNumber} is not in the batch.");
                Assert.AreEqual(ClaimStatus.Submitted, claim.Status, $"{claim.EncryptedPolicyNumber} is not marked as submitted.");
                Assert.IsNotNull(claim.SubmittedAt, $"{claim.EncryptedPolicyNumber} has no submit date.");
                foreach (var line in claim.ClaimLines)
                {
                    Assert.AreEqual(ClaimLineStatus.Pending, line.Status);
                    Assert.AreEqual(1, line.SubmissionCount);
                    Assert.IsNotNull(line.SubmittedAt);
                }
            }
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_6_2")]
        public async Task SubmitBatchAsync_LeavesTheUnselectedClaimsReadyToSend()
        {
            // Arrange
            var all = await CreateBatchClaimsAsync();

            // Act
            await _sut.SubmitBatchAsync(all.Take(10).ToArray(), _staff.UserId);

            // Assert
            foreach (var id in all.Skip(10))
            {
                var claim = await StoredClaimAsync(id);
                Assert.AreEqual(ClaimStatus.ReadyToSend, claim.Status, $"{claim.EncryptedPolicyNumber} changed status.");
                Assert.IsNull(claim.BatchId, $"{claim.EncryptedPolicyNumber} is in a batch.");
                Assert.IsNull(claim.SubmittedAt, $"{claim.EncryptedPolicyNumber} has a submit date.");
            }
        }

        [TestMethod]
        [TestCategory("TC-DEC-01_6_3")]
        public async Task SubmitBatchAsync_AlreadySubmittedClaim_IsRefused()
        {
            // Arrange
            var claimId = await CreateConsultClaimAsync("POLIS-EEN");
            await _sut.SubmitBatchAsync([claimId], _staff.UserId);

            // Act + Assert
            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SubmitBatchAsync([claimId], _staff.UserId));
            Assert.AreEqual(1, await BatchCountAsync(), "No second batch may be created.");
            Assert.AreEqual(1, (await StoredClaimAsync(claimId)).ClaimLines.Single().SubmissionCount);
        }

        #endregion
    }
}
