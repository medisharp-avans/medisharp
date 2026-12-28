
using Microsoft.EntityFrameworkCore;
using Server.Repositories;
using Server.Tests.TestDb.DataInitializers;
using Server.Utils;

namespace Server.Tests.Tests.Integration.Appointments
{
    /// <summary>
    /// Integration tests for the general data access methods of PlanningRepository.
    /// </summary>
    [TestClass]
    public class PlanningRepositoryTests : DatabaseTestBase
    {
        private PlanningRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public Task CreateSut()
        {
            _sut = new PlanningRepository(DbContext);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Creates an appointment for the given specialist.
        /// </summary>
        private async Task<Appointment> CreateAppointmentAsync(Specialist specialist)
        {
            var patient = await DbContext.Patients.FirstAsync();
            var startLocal = new DateTime(2027, 1, 5, 10, 0, 0);
            var endLocal = new DateTime(2027, 1, 5, 11, 0, 0);

            var appointment = new Appointment
            {
                PatientId = patient.Id,
                SpecialistId = specialist.Id,
                StartTime = ConvertDateTimeTo.UtcTime(startLocal),
                EndTime = ConvertDateTimeTo.UtcTime(endLocal),
                Status = AppointmentStatus.Ingepland,
                TreatmentCode = "ABC123"
            };

            DbContext.Appointments.Add(appointment);
            await DbContext.SaveChangesAsync();
            return appointment;
        }

        #region GetAllPatientsAsync

        [TestMethod]
        public async Task GetAllPatientsAsync_ReturnsPatientsWithFullName()
        {
            // Act
            var result = await _sut.GetAllPatientsAsync();

            // Assert
            Assert.IsNotEmpty(result);

            foreach (var patient in result)
            {
                Assert.IsTrue(patient.patientId > 0);
                Assert.IsFalse(string.IsNullOrWhiteSpace(patient.patientFullName));
            }
        }

        [TestMethod]
        public async Task GetAllPatientsAsync_ReturnsSearchablePatientDetails()
        {
            // Arrange
            var expected = await DbContext.Patients
                .Include(p => p.User)
                .FirstAsync(p => p.Bsn == "111222333", TestContext.CancellationToken);

            // Act
            var result = await _sut.GetAllPatientsAsync();

            // Assert
            var patient = result.Single(p => p.patientId == expected.Id);
            Assert.AreEqual(expected.Bsn, patient.Bsn);
            Assert.AreEqual(expected.User!.Email, patient.Email);
            Assert.AreEqual(expected.PhoneNumber, patient.PhoneNumber);
        }

        [TestMethod]
        public async Task GetAllPatientsAsync_PatientWithoutAccount_ReturnsContactEmailAndPostalCode()
        {
            // Arrange
            var patientWithoutAccount = new Patient
            {
                IsTemporaryPatient = true,
                Bsn = "123456782",
                FirstName = "Emma",
                LastName = "Verwezen",
                Email = "emma@example.nl",
                PostalCode = "1234AB",
                HouseNumber = "12"
            };
            DbContext.Patients.Add(patientWithoutAccount);
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);

            // Act
            var result = await _sut.GetAllPatientsAsync();

            // Assert
            var patient = result.Single(p => p.patientId == patientWithoutAccount.Id);
            Assert.AreEqual("emma@example.nl", patient.Email);
            Assert.AreEqual("1234AB", patient.PostalCode);
            Assert.AreEqual("12", patient.HouseNumber);
        }

        #endregion

        #region GetCodesBySpecialism

        [TestMethod]
        public async Task GetCodesBySpecialism_ValidSpecialism_ReturnsMatchingActiveCodes()
        {
            // Arrange
            var existingCode = await DbContext.TreatmentCodes
                .FirstAsync(TestContext.CancellationToken);

            var specialism = existingCode.Specialism.ToString();

            // Act
            var result = await _sut.GetCodesBySpecialism(specialism);

            // Assert
            Assert.IsNotEmpty(result);

            Assert.IsTrue(
                result.All(c => c.Specialism == existingCode.Specialism),
                "Alle zorgcodes moeten bij het opgegeven specialisme horen.");

            Assert.IsTrue(
                result.All(c => c.IsActive),
                "Inactieve zorgcodes mogen niet worden teruggegeven.");
        }

        [TestMethod]
        public async Task GetCodesBySpecialism_LowercaseSpecialism_ReturnsMatchingCodes()
        {
            // Arrange
            var existingCode = await DbContext.TreatmentCodes
                .FirstAsync(TestContext.CancellationToken);

            var specialism = existingCode.Specialism
                .ToString()
                .ToLowerInvariant();

            // Act
            var result = await _sut.GetCodesBySpecialism(specialism);

            // Assert
            Assert.IsNotEmpty(result);

            Assert.IsTrue(
                result.All(c => c.Specialism == existingCode.Specialism));
        }

        [TestMethod]
        public async Task GetCodesBySpecialism_InvalidSpecialism_ReturnsEmptyList()
        {
            // Act
            var result = await _sut.GetCodesBySpecialism("BestaatNiet");

            // Assert
            Assert.IsEmpty(result);
        }

        #endregion

        #region GetSpecialistsBySpecialism

        [TestMethod]
        public async Task GetSpecialistsBySpecialism_ValidSpecialism_ReturnsMatchingSpecialists()
        {
            // Arrange
            var existingSpecialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            var specialism = existingSpecialist.Specialism.ToString();

            // Act
            var result = await _sut.GetSpecialistsBySpecialism(specialism);

            // Assert
            Assert.IsNotEmpty(result);

            foreach (var specialist in result)
            {
                Assert.IsTrue(specialist.SpecialistId > 0);

                Assert.IsFalse(
                    string.IsNullOrWhiteSpace(specialist.SpecialistFullName));

                Assert.AreEqual(specialism, specialist.Specialism);
            }
        }

        [TestMethod]
        public async Task GetSpecialistsBySpecialism_LowercaseSpecialism_ReturnsMatchingSpecialists()
        {
            // Arrange
            var existingSpecialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            var specialism = existingSpecialist.Specialism
                .ToString()
                .ToLowerInvariant();

            // Act
            var result = await _sut.GetSpecialistsBySpecialism(specialism);

            // Assert
            Assert.IsNotEmpty(result);

            Assert.IsTrue(
                result.All(s => s.Specialism == existingSpecialist.Specialism.ToString()));
        }

        [TestMethod]
        public async Task GetSpecialistsBySpecialism_InvalidSpecialism_ReturnsEmptyList()
        {
            // Act
            var result = await _sut.GetSpecialistsBySpecialism("BestaatNiet");

            // Assert
            Assert.IsEmpty(result);
        }

        [TestMethod]
        [DataRow(true, UserRole.Specialist, DisplayName = "Gedeactiveerd account")]
        [DataRow(false, UserRole.Ziekenhuismedewerker, DisplayName = "Niet langer de rol Specialist")]
        public async Task SpecialistLookups_FormerSpecialist_IsNotOfferedForNewAppointments(bool deactivated, UserRole role)
        {
            // Arrange
            var former = await DbContext.Specialists
                .Include(s => s.User)
                .FirstAsync(s => s.Specialism == Specialism.KNO, TestContext.CancellationToken);
            former.User.DeactivatedAt = deactivated ? DateTime.UtcNow : null;
            former.User.Role = role;
            await DbContext.SaveChangesAsync(TestContext.CancellationToken);

            // Act
            var searchResult = await _sut.GetSpecialistsBySpecialism(nameof(Specialism.KNO));
            var forReferral = await _sut.GetSpecialistsForReferralAsync(Specialism.KNO, TestContext.CancellationToken);

            // Assert: the other KNO specialist is still offered.
            Assert.IsNotEmpty(searchResult);
            Assert.IsNotEmpty(forReferral);
            Assert.IsFalse(searchResult.Any(s => s.SpecialistId == former.Id));
            Assert.IsFalse(forReferral.Any(s => s.Id == former.Id));
        }

        #endregion

        #region GetSpecialistAsync

        [TestMethod]
        public async Task GetSpecialistAsync_ExistingUserId_ReturnsSpecialist()
        {
            // Arrange
            var expectedSpecialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            // Act
            var result = await _sut.GetSpecialistAsync(expectedSpecialist.UserId);

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedSpecialist.Id, result.Id);
            Assert.AreEqual(expectedSpecialist.UserId, result.UserId);
        }

        [TestMethod]
        public async Task GetSpecialistAsync_UnknownUserId_ReturnsNull()
        {
            // Act
            var result = await _sut.GetSpecialistAsync(int.MaxValue);

            // Assert
            Assert.IsNull(result);
        }

        #endregion

        #region HasOverlapAsync

        [TestMethod]
        public async Task HasOverlapAsync_ExistingAppointment_ReturnsTrue()
        {
            // Arrange
            var specialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            var appointment = await CreateAppointmentAsync(specialist);
            var startLocal = ConvertDateTimeTo.DutchTime(appointment.StartTime);
            var endLocal = ConvertDateTimeTo.DutchTime(appointment.EndTime);

            // Act
            var result = await _sut.HasOverlapAsync(
                appointment.SpecialistId,
                startLocal,
                endLocal);

            // Assert
            Assert.IsTrue(result);
        }

        [TestMethod]
        public async Task HasOverlapAsync_AdjacentTimeSlot_ReturnsFalse()
        {
            // Arrange
            var specialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            var appointment = await CreateAppointmentAsync(specialist);
            var endLocal = ConvertDateTimeTo.DutchTime(appointment.EndTime);

            // Act: new appointment starts exactly when the existing appointment ends.
            var result = await _sut.HasOverlapAsync(
                specialist.Id,
                endLocal,
                endLocal.AddHours(1));

            // Assert
            Assert.IsFalse(result);
        }

        #endregion

        #region GetBusyIntervalsAsync

        [TestMethod]
        public async Task GetBusyIntervalsAsync_WithAppointmentAndExternalEvent_ReturnsBothIntervals()
        {
            // Arrange
            var specialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            await CreateAppointmentAsync(specialist);

            DbContext.ExternalCalendarEvents.Add(new ExternalCalendarEvent
            {
                SpecialistId = specialist.Id,
                ExternalUid = "ext-123",
                Title = "Privé afspraak",
                StartUtc = new DateTime(2027, 1, 5, 13, 0, 0, DateTimeKind.Utc),
                EndUtc = new DateTime(2027, 1, 5, 14, 0, 0, DateTimeKind.Utc),
                IsAllDay = false
            });

            await DbContext.SaveChangesAsync();

            var windowStart = new DateTime(2027, 1, 5, 0, 0, 0);
            var windowEnd = new DateTime(2027, 1, 26, 0, 0, 0);

            // Act
            var result = await _sut.GetBusyIntervalsAsync(
                specialist.Id,
                windowStart,
                windowEnd);

            // Assert
            Assert.AreEqual(2, result.Count);

            Assert.IsTrue(result.Any(r =>
                r.Start == new DateTime(2027, 1, 5, 10, 0, 0) &&
                r.End == new DateTime(2027, 1, 5, 11, 0, 0)));

            Assert.IsTrue(result.Any(r =>
                r.Start == new DateTime(2027, 1, 5, 14, 0, 0) &&
                r.End == new DateTime(2027, 1, 5, 15, 0, 0)));
        }

        [TestMethod]
        public async Task GetBusyIntervalsAsync_OutsideSearchWindow_ReturnsEmptyList()
        {
            // Arrange
            var specialist = await DbContext.Specialists
                .FirstAsync(TestContext.CancellationToken);

            await CreateAppointmentAsync(specialist);

            var windowStart = new DateTime(2027, 2, 1, 0, 0, 0);
            var windowEnd = new DateTime(2027, 2, 22, 0, 0, 0);

            // Act
            var result = await _sut.GetBusyIntervalsAsync(
                specialist.Id,
                windowStart,
                windowEnd);

            // Assert
            Assert.AreEqual(0, result.Count);
        }

        #endregion
    }
}
