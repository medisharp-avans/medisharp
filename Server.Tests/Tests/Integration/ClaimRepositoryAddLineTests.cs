using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.Claims_and_invoices;
using Server.Models.Enums;
using Server.Models.Enums.Claims_and_invoices;
using Server.Repositories;
using Server.Tests.TestDb;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Covers putting a fulfilled appointment on a claim against the test database: the open claim is reused,
    /// a new claim is made when there is none, and a double claim is refused by the unique index.
    /// These tests need a relational test database; the in-memory provider ignores unique and filtered indexes.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")] // replace with the requirement id of this feature
    public class ClaimRepositoryAddLineTests : DatabaseTestBase
    {
        private const string PolicyNumber = "POLIS-TEST";

        private ClaimRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return TestDECDataInitializer.SeedAsync;
        }

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new ClaimRepository(DbContext);
        }

        private Task<Claim> ClaimByPolicyAsync(string policyNumber) =>
            DbContext.Claims.AsNoTracking()
                .Include(c => c.ClaimLines)
                .SingleAsync(c => c.PolicyNumber == policyNumber, TestContext.CancellationToken);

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
                    DurationInQuarters = 1, // the table requires more than 0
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
            var patientId = (await ClaimByPolicyAsync("POLIS-BBB")).PatientId;
            var patient = await DbContext.Set<Patient>().AsNoTracking()
                .SingleAsync(p => p.Id == patientId, TestContext.CancellationToken);
            var appointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, 80m);

            var result = await _sut.GetClaimableAppointmentAsync(appointment.Id);

            Assert.IsNotNull(result);
            Assert.AreEqual(patientId, result.PatientId);
            Assert.IsTrue(result.HasInsurance);
            Assert.AreEqual("PATIENT-EMMA", patient.PolicyNumber);
            Assert.AreEqual(patient.PolicyNumber, result.PolicyNumber);
            Assert.AreEqual(AppointmentStatus.Voltooid, result.Status);
            Assert.AreEqual(80m, result.Amount);
        }

        [TestMethod]
        public async Task GetClaimableAppointmentAsync_WithoutReferral_ReturnsNoAmount()
        {
            var patientId = (await ClaimByPolicyAsync("POLIS-BBB")).PatientId;
            var appointment = await AddAppointmentAsync(patientId, AppointmentStatus.Voltooid, cost: null);

            var result = await _sut.GetClaimableAppointmentAsync(appointment.Id);

            Assert.IsNotNull(result);
            Assert.IsNull(result.Amount);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_PatientHasOpenClaim_AddsTheLineToThatClaim()
        {
            var open = await ClaimByPolicyAsync("POLIS-BBB"); // ToReview, two lines
            var appointment = await AddAppointmentAsync(open.PatientId, AppointmentStatus.Voltooid, 80m);
            var claimsBefore = await DbContext.Claims.CountAsync(TestContext.CancellationToken);

            var result = await _sut.AddLineToOpenClaimAsync(open.PatientId, PolicyNumber, appointment.Id, 80m);

            Assert.AreEqual(open.Id, result.Id);
            Assert.AreEqual(claimsBefore, await DbContext.Claims.CountAsync(TestContext.CancellationToken));

            var stored = await ClaimByPolicyAsync("POLIS-BBB");
            Assert.HasCount(3, stored.ClaimLines);
            var line = stored.ClaimLines.Single(l => l.AppointmentId == appointment.Id);
            Assert.AreEqual(80m, line.SubmittedAmount);
            Assert.AreEqual(ClaimLineStatus.Pending, line.Status);
            Assert.IsGreaterThan(open.LastModifiedAt, stored.LastModifiedAt);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_PatientHasProcessedAndOpenClaim_UsesTheOpenOne()
        {
            // Jan has POLIS-AAA (Processed) and POLIS-DDD (ToReview).
            var processed = await ClaimByPolicyAsync("POLIS-AAA");
            var open = await ClaimByPolicyAsync("POLIS-DDD");
            Assert.AreEqual(processed.PatientId, open.PatientId, "The seed is expected to give both claims to the same patient.");
            var appointment = await AddAppointmentAsync(open.PatientId, AppointmentStatus.Voltooid, 50m);

            var result = await _sut.AddLineToOpenClaimAsync(open.PatientId, PolicyNumber, appointment.Id, 50m);

            Assert.AreEqual(open.Id, result.Id);
            var untouched = await ClaimByPolicyAsync("POLIS-AAA");
            Assert.AreEqual(processed.ClaimLines.Count, untouched.ClaimLines.Count);
            Assert.AreEqual(processed.LastModifiedAt, untouched.LastModifiedAt);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_PatientHasNoOpenClaim_CreatesANewClaimAndLeavesTheReviewedOneAlone()
        {
            var reviewed = await ClaimByPolicyAsync("POLIS-CCC"); // ReadyToSend, Piet has no open claim
            var appointment = await AddAppointmentAsync(reviewed.PatientId, AppointmentStatus.Voltooid, 60m);

            var result = await _sut.AddLineToOpenClaimAsync(reviewed.PatientId, PolicyNumber, appointment.Id, 60m);

            Assert.AreNotEqual(reviewed.Id, result.Id);
            Assert.AreEqual(ClaimStatus.ToReview, result.Status);
            Assert.AreEqual(PolicyNumber, result.PolicyNumber);
            Assert.AreEqual(reviewed.PatientId, result.PatientId);

            var untouched = await ClaimByPolicyAsync("POLIS-CCC");
            Assert.AreEqual(reviewed.ClaimLines.Count, untouched.ClaimLines.Count);
            Assert.AreEqual(reviewed.LastModifiedAt, untouched.LastModifiedAt);
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_TwoAppointmentsOfTheSamePatient_EndUpOnOneClaim()
        {
            var reviewed = await ClaimByPolicyAsync("POLIS-CCC");
            var first = await AddAppointmentAsync(reviewed.PatientId, AppointmentStatus.Voltooid, 60m);
            var second = await AddAppointmentAsync(reviewed.PatientId, AppointmentStatus.Voltooid, 40m);

            var one = await _sut.AddLineToOpenClaimAsync(reviewed.PatientId, PolicyNumber, first.Id, 60m);
            var two = await _sut.AddLineToOpenClaimAsync(reviewed.PatientId, PolicyNumber, second.Id, 40m);

            Assert.AreEqual(one.Id, two.Id);
            Assert.AreEqual(2, await DbContext.ClaimLines.CountAsync(l => l.ClaimId == one.Id, TestContext.CancellationToken));
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_AppointmentAlreadyClaimed_ThrowsAndAddsNothing()
        {
            var open = await ClaimByPolicyAsync("POLIS-BBB");
            var claimedAppointmentId = open.ClaimLines.First().AppointmentId;
            var linesBefore = await DbContext.ClaimLines.CountAsync(TestContext.CancellationToken);

            await Assert.ThrowsExactlyAsync<AppointmentAlreadyClaimedException>(
                () => _sut.AddLineToOpenClaimAsync(open.PatientId, PolicyNumber, claimedAppointmentId, 80m));

            Assert.AreEqual(linesBefore, await DbContext.ClaimLines.CountAsync(TestContext.CancellationToken));
        }

        [TestMethod]
        public async Task AddLineToOpenClaimAsync_InvalidPatientId_ThrowsDbUpdateException()
        {
            var appointment = await AddAppointmentAsync(
                (await ClaimByPolicyAsync("POLIS-BBB")).PatientId,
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
    }
}