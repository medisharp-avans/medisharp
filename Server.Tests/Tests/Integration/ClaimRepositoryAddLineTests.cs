using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Repositories.Claims;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Covers putting a fulfilled appointment on a claim against the test database: the open claim is reused,
    /// a new claim is made when there is none, and a double claim is refused by the unique index.
    /// These tests need a relational test database; the in-memory provider ignores unique and filtered indexes.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class ClaimRepositoryAddLineTests : DatabaseTestBase
    {
        private const string PolicyNumber = "POLIS-TEST";
        private const string ClaimPolicyNumberPurpose = "ClaimPolicyNumbers";

        private ClaimRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return TestDECDataInitializer.SeedAsync;
        }

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new ClaimRepository(DbContext, TestEncryptionService.Instance);
        }

        private Task<int> PatientIdByEmailAsync(string email) =>
            DbContext.Set<Patient>()
                .Where(p => p.User.Email == email)
                .Select(p => p.Id)
                .SingleAsync(TestContext.CancellationToken);

        private Task<Claim> ClaimByPatientAndStatusAsync(int patientId, ClaimStatus status) =>
            DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(
                    c => c.PatientId == patientId && c.Status == status,
                    TestContext.CancellationToken);

        private string DecryptClaimPolicyNumber(string encryptedPolicyNumber) =>
            TestEncryptionService.Instance.Decrypt(
                encryptedPolicyNumber,
                ClaimPolicyNumberPurpose);

        /// <summary>Creates an appointment for the patient. With a cost it gets a referral with a new treatment code.</summary>
        private async Task<Appointment> AddAppointmentAsync(int patientId, AppointmentStatus status, decimal? cost)
        {
            var specialist = await DbContext.Set<Specialist>().FirstAsync(TestContext.CancellationToken);

            Referral? referral = null;
            if (cost is { } treatmentCost)
            {
                var practitioner = await DbContext.Set<GeneralPractitioner>().FirstAsync(TestContext.CancellationToken);
                var treatment = new TreatmentCode
                {
                    Code = "T" + Guid.NewGuid().ToString("N")[..9],
                    Description = "Test treatment",
                    Specialism = Specialism.Cardiologie,
                    DurationInQuarters = 1,
                    Cost = treatmentCost
                };
                referral = new Referral
                {
                    PatientId = patientId,
                    GeneralPractitionerId = practitioner.Id,
                    Specialism = Specialism.Cardiologie,
                    TreatmentCode = treatment.Code,
                    TreatmentCodeDetails = treatment
                };
            }

            var appointment = new Appointment
            {
                PatientId = patientId,
                SpecialistId = specialist.Id,
                Referral = referral,
                TreatmentCode = referral?.TreatmentCode,
                StartTime = DateTime.UtcNow.AddDays(-1),
                EndTime = DateTime.UtcNow.AddDays(-1).AddMinutes(15),
                Status = status
            };

            DbContext.Appointments.Add(appointment);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
            return appointment;
        }

        [TestMethod]
        public async Task GetClaimableAppointmentAsync_UnknownAppointment_ReturnsNull()
        {
            Assert.IsNull(await _sut.GetClaimableAppointmentAsync(-1));
        }

        [TestMethod]
        public async Task GetClaimableAppointmentAsync_WithReferral_ReturnsPatientPolicyAndTreatmentCost()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var patient = await DbContext.Set<Patient>().AsNoTracking()
                .SingleAsync(p => p.Id == patientId, TestContext.CancellationToken);
            var appointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, 80m);

            var result = await _sut.GetClaimableAppointmentAsync(appointment.Id);

            Assert.IsNotNull(result);
            Assert.AreEqual(patientId, result.PatientId);
            Assert.IsTrue(result.HasInsurance);
            Assert.AreEqual("PATIENT-EMMA",
                TestEncryptionService.Decrypt(
                    DbContext,
                    patient.EncryptedPolicyNumber!,
                    "PatientPolicyNumbers"));
            Assert.AreEqual(patient.EncryptedPolicyNumber, result.EncryptedPolicyNumber);
            Assert.AreEqual(AppointmentStatus.Voltooid, result.Status);
            Assert.AreEqual(80m, result.Amount);
        }

        [TestMethod]
        public async Task GetClaimableAppointmentAsync_WithoutReferral_ReturnsNoAmount()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var appointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, cost: null);

            var result = await _sut.GetClaimableAppointmentAsync(appointment.Id);

            Assert.IsNotNull(result);
            Assert.IsNull(result.Amount);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_PatientHasOpenClaim_AddsTheLineToThatClaim()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var open = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ToReview);
            var appointment = await AddAppointmentAsync(open.PatientId, AppointmentStatus.Voltooid, 80m);
            var claimsBefore = await DbContext.Claims.CountAsync(TestContext.CancellationToken);

            var result = await _sut.AddLineToOpenClaimAsync(open.PatientId, PolicyNumber, appointment.Id, 80m);

            Assert.AreEqual(open.Id, result.Id);
            Assert.AreEqual(claimsBefore, await DbContext.Claims.CountAsync(TestContext.CancellationToken));

            var stored = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ToReview);
            Assert.HasCount(3, stored.ClaimLines);
            var line = stored.ClaimLines.Single(l => l.AppointmentId == appointment.Id);
            Assert.AreEqual(80m, line.SubmittedAmount);
            Assert.AreEqual(ClaimLineStatus.Pending, line.Status);
            Assert.IsGreaterThan(open.LastModifiedAt, stored.LastModifiedAt);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_PatientHasProcessedAndOpenClaim_UsesTheOpenOne()
        {
            var patientId = await PatientIdByEmailAsync("jan.jansen@test.nl");
            var processed = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.Processed);
            var open = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ToReview);
            var appointment = await AddAppointmentAsync(open.PatientId, AppointmentStatus.Voltooid, 50m);

            var result = await _sut.AddLineToOpenClaimAsync(open.PatientId, PolicyNumber, appointment.Id, 50m);

            Assert.AreEqual(open.Id, result.Id);
            var untouched = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.Processed);
            Assert.AreEqual(processed.ClaimLines.Count, untouched.ClaimLines.Count);
            Assert.AreEqual(processed.LastModifiedAt, untouched.LastModifiedAt);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_PatientHasNoOpenClaim_CreatesANewClaimAndLeavesTheReviewedOneAlone()
        {
            var patientId = await PatientIdByEmailAsync("piet.bakker@test.nl");
            var reviewed = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ReadyToSend);
            var appointment = await AddAppointmentAsync(reviewed.PatientId, AppointmentStatus.Voltooid, 60m);

            var result = await _sut.AddLineToOpenClaimAsync(reviewed.PatientId, PolicyNumber, appointment.Id, 60m);

            Assert.AreNotEqual(reviewed.Id, result.Id);
            Assert.AreEqual(ClaimStatus.ToReview, result.Status);
            Assert.AreEqual(PolicyNumber, DecryptClaimPolicyNumber(result.EncryptedPolicyNumber));
            Assert.AreEqual(reviewed.PatientId, result.PatientId);

            var untouched = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ReadyToSend);
            Assert.AreEqual(reviewed.ClaimLines.Count, untouched.ClaimLines.Count);
            Assert.AreEqual(reviewed.LastModifiedAt, untouched.LastModifiedAt);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_TwoAppointmentsOfTheSamePatient_EndUpOnOneClaim()
        {
            var patientId = await PatientIdByEmailAsync("piet.bakker@test.nl");
            var reviewed = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ReadyToSend);
            var first = await AddAppointmentAsync(reviewed.PatientId, AppointmentStatus.Voltooid, 60m);
            var second = await AddAppointmentAsync(reviewed.PatientId, AppointmentStatus.Voltooid, 40m);

            var one = await _sut.AddLineToOpenClaimAsync(reviewed.PatientId, PolicyNumber, first.Id, 60m);
            var two = await _sut.AddLineToOpenClaimAsync(reviewed.PatientId, PolicyNumber, second.Id, 40m);

            Assert.AreEqual(one.Id, two.Id);
            Assert.AreEqual(
                2,
                await DbContext.ClaimLines.CountAsync(
                    l => l.ClaimId == one.Id,
                    TestContext.CancellationToken));
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_AppointmentAlreadyClaimed_ThrowsAndAddsNothing()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var open = await ClaimByPatientAndStatusAsync(patientId, ClaimStatus.ToReview);
            var claimedAppointmentId = open.ClaimLines.First().AppointmentId;
            var linesBefore = await DbContext.ClaimLines.CountAsync(TestContext.CancellationToken);

            await Assert.ThrowsExactlyAsync<AppointmentAlreadyClaimedException>(
                () => _sut.AddLineToOpenClaimAsync(
                    open.PatientId,
                    PolicyNumber,
                    claimedAppointmentId,
                    80m));

            Assert.AreEqual(linesBefore, await DbContext.ClaimLines.CountAsync(TestContext.CancellationToken));
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_InvalidPatientId_ThrowsDbUpdateException()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var appointment = await AddAppointmentAsync(
                patientId,
                AppointmentStatus.Voltooid,
                80m);

            var claimsBefore = await DbContext.Claims.CountAsync(TestContext.CancellationToken);
            var linesBefore = await DbContext.ClaimLines.CountAsync(TestContext.CancellationToken);

            await Assert.ThrowsExactlyAsync<DbUpdateException>(
                () => _sut.AddLineToOpenClaimAsync(
                    -1,
                    PolicyNumber,
                    appointment.Id,
                    80m));

            Assert.AreEqual(
                claimsBefore,
                await DbContext.Claims.CountAsync(TestContext.CancellationToken));

            Assert.AreEqual(
                linesBefore,
                await DbContext.ClaimLines.CountAsync(TestContext.CancellationToken));
        }

        /// <summary>Adds <paramref name="count"/> completed appointments with lines to <paramref name="claim"/>.</summary>
        private async Task FillClaimLinesAsync(Claim claim, int count, decimal amount = 25m)
        {
            for (var i = 0; i < count; i++)
            {
                var appointment = await AddAppointmentAsync(claim.PatientId, AppointmentStatus.Voltooid, amount);
                claim.ClaimLines.Add(new ClaimLine
                {
                    AppointmentId = appointment.Id,
                    SubmittedAmount = amount
                });
            }

            claim.LastModifiedAt = DateTime.UtcNow;
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_OpenClaimHasNineLines_AddsTenthLineToSameClaim()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var open = await DbContext.Claims
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.PatientId == patientId && c.Status == ClaimStatus.ToReview, TestContext.CancellationToken);

            var neededLines = Math.Max(0, 9 - open.ClaimLines.Count);
            await FillClaimLinesAsync(open, neededLines);

            var claimsBefore = await DbContext.Claims.CountAsync(TestContext.CancellationToken);
            var tenthAppointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, 75m);

            var result = await _sut.AddLineToOpenClaimAsync(patientId, PolicyNumber, tenthAppointment.Id, 75m);

            Assert.AreEqual(open.Id, result.Id);
            Assert.AreEqual(claimsBefore, await DbContext.Claims.CountAsync(TestContext.CancellationToken));

            var stored = await DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.Id == open.Id, TestContext.CancellationToken);
            Assert.HasCount(10, stored.ClaimLines);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_OpenClaimHasTenLines_CreatesNewOpenClaimAndLeavesFullClaimUntouched()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var fullClaim = await DbContext.Claims
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.PatientId == patientId && c.Status == ClaimStatus.ToReview, TestContext.CancellationToken);

            var neededLines = Math.Max(0, 10 - fullClaim.ClaimLines.Count);
            await FillClaimLinesAsync(fullClaim, neededLines);
            var fullClaimModifiedBefore = fullClaim.LastModifiedAt;

            var claimsBefore = await DbContext.Claims.CountAsync(TestContext.CancellationToken);
            var eleventhAppointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, 90m);

            var result = await _sut.AddLineToOpenClaimAsync(patientId, PolicyNumber, eleventhAppointment.Id, 90m);

            Assert.AreNotEqual(fullClaim.Id, result.Id);
            Assert.AreEqual(ClaimStatus.ToReview, result.Status);
            Assert.AreEqual(claimsBefore + 1, await DbContext.Claims.CountAsync(TestContext.CancellationToken));

            var storedFullClaim = await DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.Id == fullClaim.Id, TestContext.CancellationToken);
            Assert.HasCount(10, storedFullClaim.ClaimLines);
            Assert.AreEqual(fullClaimModifiedBefore, storedFullClaim.LastModifiedAt);

            var storedNewClaim = await DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.Id == result.Id, TestContext.CancellationToken);
            Assert.HasCount(1, storedNewClaim.ClaimLines);
            Assert.AreEqual(eleventhAppointment.Id, storedNewClaim.ClaimLines.Single().AppointmentId);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_FullAndNonFullOpenClaimsExist_ReusesOpenClaimUnderLimit()
        {
            var patientId = await PatientIdByEmailAsync("emma.devries@test.nl");
            var firstClaim = await DbContext.Claims
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.PatientId == patientId && c.Status == ClaimStatus.ToReview, TestContext.CancellationToken);

            await FillClaimLinesAsync(firstClaim, Math.Max(0, 10 - firstClaim.ClaimLines.Count));

            var secondOpenClaim = new Claim
            {
                PatientId = patientId,
                Status = ClaimStatus.ToReview,
                EncryptedPolicyNumber = TestEncryptionService.Instance.Encrypt(PolicyNumber, ClaimPolicyNumberPurpose),
                CreatedAt = DateTime.UtcNow.AddMinutes(1),
                LastModifiedAt = DateTime.UtcNow.AddMinutes(1)
            };
            DbContext.Claims.Add(secondOpenClaim);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);

            var appointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, 55m);
            var result = await _sut.AddLineToOpenClaimAsync(patientId, PolicyNumber, appointment.Id, 55m);

            Assert.AreEqual(secondOpenClaim.Id, result.Id);

            var storedFirst = await DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.Id == firstClaim.Id, TestContext.CancellationToken);
            Assert.HasCount(10, storedFirst.ClaimLines);

            var storedSecond = await DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.Id == secondOpenClaim.Id, TestContext.CancellationToken);
            Assert.HasCount(1, storedSecond.ClaimLines);
        }
    }
}
