using Server.Utils;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.Appointments
{
    /// <summary>
    /// Integration tests for cancelling appointments (AFS-04a) against the test database:
    /// a cancelled slot can be booked again, a late cancellation keeps its own status (for DEC-04),
    /// and the overview only returns the appointments the caller may see.
    /// Uses the AFS seed: patients Jan Jansen, Piet Pietersen and Anna de Boer, specialists Dr. De Vries and Dr. Bakker (KNO).
    /// </summary>
    [TestClass]
    public class AppointmentCancellationRepositoryTests : DatabaseTestBase
    {
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string DeVries = "Dr. De Vries";
        private const string Bakker = "Dr. Bakker";

        private static readonly DateTime Start = new(2027, 1, 12, 10, 0, 0);

        private AppointmentRepository _sut = null!;
        private PlanningRepository _planning = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer() => Afs04TestDataInitializer.SeedAsync;

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new AppointmentRepository(DbContext);
            _planning = new PlanningRepository(DbContext);
        }

        private static async Task<string> StatusAsync(int appointmentId) =>
            (string)(await TestDatabase.QueryAsync("SELECT Status FROM Appointments WHERE Id = @id",
                new SqlParameter("@id", appointmentId))).Rows[0][0];

        private async Task CancelAsync(int appointmentId, AppointmentStatus status)
        {
            var appointment = await _sut.GetForChangeAsync(appointmentId);
            appointment!.Status = status;
            await _sut.SaveChangesAsync();
        }

        private static CreateAppointmentDTO AppointmentDto(int patientId, int specialistId) => new()
        {
            PatientId = patientId,
            SpecialistId = specialistId,
            StartTime = ConvertDateTimeTo.UtcTime(Start),
            EndTime = ConvertDateTimeTo.UtcTime(Start.AddHours(1)),
            TreatmentCode = "KNO002"
        };

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task SaveCancellation_Geannuleerd_StoresStatus()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);

            await CancelAsync(id, AppointmentStatus.Geannuleerd);

            Assert.AreEqual("Geannuleerd", await StatusAsync(id));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        [DataRow(AppointmentStatus.Geannuleerd)]
        [DataRow(AppointmentStatus.TeLaatGeannuleerd)]
        public async Task CancelledSlot_CanBeBookedAgainAtTheSameStartTime(AppointmentStatus cancelledStatus)
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await CancelAsync(id, cancelledStatus);
            var piet = await AfsAppointmentsQueries.PatientIdAsync(Piet);
            var deVries = await AfsAppointmentsQueries.SpecialistIdAsync(DeVries);

            var newAppointment = await _sut.CreateAsync(AppointmentDto(piet, deVries));

            Assert.IsGreaterThan(0, newAppointment.Id);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        [DataRow(AppointmentStatus.Geannuleerd)]
        [DataRow(AppointmentStatus.TeLaatGeannuleerd)]
        public async Task CancelledSlot_IsNoLongerBusyForThePlanning(AppointmentStatus cancelledStatus)
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            var deVries = await AfsAppointmentsQueries.SpecialistIdAsync(DeVries);
            Assert.IsTrue(await _planning.HasOverlapAsync(deVries, Start, Start.AddHours(1)));

            await CancelAsync(id, cancelledStatus);

            Assert.IsFalse(await _planning.HasOverlapAsync(deVries, Start, Start.AddHours(1)));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task PlannedSlot_CannotBeBookedTwice()
        {
            await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            var piet = await AfsAppointmentsQueries.PatientIdAsync(Piet);
            var deVries = await AfsAppointmentsQueries.SpecialistIdAsync(DeVries);

            await Assert.ThrowsExactlyAsync<SlotUnavailableException>(() =>
                _sut.CreateAsync(AppointmentDto(piet, deVries)));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_5_1")]
        public async Task SaveCancellation_TeLaatGeannuleerd_StoresTheLabelForDec04()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);

            await CancelAsync(id, AppointmentStatus.TeLaatGeannuleerd);

            Assert.AreEqual("TeLaatGeannuleerd", await StatusAsync(id));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_5_1")]
        public async Task SaveChanges_TwoCancellationsAtTheSameTime_OnlyTheFirstOneIsSaved()
        {
            // A patient (late, so costs) and an employee (free) both opened the planned appointment.
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await using var employeeContext = TestDatabase.CreateDbContext();
            var employeeRepository = new AppointmentRepository(employeeContext);
            var byPatient = await _sut.GetForChangeAsync(id);
            var byEmployee = await employeeRepository.GetForChangeAsync(id);

            byPatient!.Status = AppointmentStatus.TeLaatGeannuleerd;
            await _sut.SaveChangesAsync();
            byEmployee!.Status = AppointmentStatus.Geannuleerd;

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() => employeeRepository.SaveChangesAsync());
            Assert.AreEqual("TeLaatGeannuleerd", await StatusAsync(id));
        }

        [TestMethod]
        public async Task GetForChange_LoadsAppointmentTreatmentCost()
        {
            var patientId = await AfsAppointmentsQueries.PatientIdAsync(Jan);
            var specialistId = await AfsAppointmentsQueries.SpecialistIdAsync(DeVries);
            var created = await _sut.CreateAsync(AppointmentDto(patientId, specialistId));

            var appointment = await _sut.GetForChangeAsync(created.Id);

            Assert.IsNotNull(appointment);
            Assert.IsNull(appointment.ReferralId);
            Assert.AreEqual(180.00m, appointment.TreatmentCodeDetails!.Cost);
        }

        [TestMethod]
        public async Task GetForChange_UnknownId_ReturnsNull()
        {
            Assert.IsNull(await _sut.GetForChangeAsync(999999));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_6_1")]
        public async Task GetPatientIdByUserId_ReturnsPatientOfThatUser()
        {
            var userId = Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT Id FROM Users WHERE Email = 'jan.jansen@test.nl'")).Rows[0][0]);

            var patientId = await _sut.GetPatientIdByUserIdAsync(userId);

            Assert.AreEqual(await AfsAppointmentsQueries.PatientIdAsync(Jan), patientId);
        }

        [TestMethod]
        public async Task GetPatientIdByUserId_UserWithoutPatient_ReturnsNull()
        {
            var userId = Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT Id FROM Users WHERE Email = 'devries@test.nl'")).Rows[0][0]);

            Assert.IsNull(await _sut.GetPatientIdByUserIdAsync(userId));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_6_1")]
        public async Task GetOverview_ForPatient_OnlyReturnsOwnAppointmentsWithNames()
        {
            await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, Start);
            var jan = await AfsAppointmentsQueries.PatientIdAsync(Jan);

            var items = await _sut.GetOverviewAsync(jan, null, Start.AddDays(-1), Start.AddDays(1));

            Assert.HasCount(1, items);
            Assert.AreEqual(Jan, items[0].PatientName);
            Assert.AreEqual(DeVries, items[0].SpecialistName);
            Assert.AreEqual("KNO", items[0].Specialism);
            Assert.AreEqual("Ingepland", items[0].Status);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_3_2")]
        public async Task GetOverview_ForSpecialist_OnlyReturnsOwnAppointments()
        {
            await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, Start);
            var bakker = await AfsAppointmentsQueries.SpecialistIdAsync(Bakker);

            var items = await _sut.GetOverviewAsync(null, bakker, Start.AddDays(-1), Start.AddDays(1));

            Assert.HasCount(1, items);
            Assert.AreEqual(Bakker, items[0].SpecialistName);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task GetOverview_ForEmployee_ReturnsAllAppointmentsInPeriodSortedByStart()
        {
            await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start.AddHours(2));
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, Start);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, Bakker, Start.AddDays(30));

            var items = await _sut.GetOverviewAsync(null, null, Start.AddDays(-1), Start.AddDays(1));

            Assert.HasCount(2, items);
            Assert.IsLessThan(items[1].StartTime, items[0].StartTime);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task GetOverview_CancelledAppointment_StaysVisibleWithItsStatus()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await CancelAsync(id, AppointmentStatus.Geannuleerd);

            var items = await _sut.GetOverviewAsync(null, null, Start.AddDays(-1), Start.AddDays(1));

            Assert.AreEqual("Geannuleerd", items.Single().Status);
        }

        [TestMethod]
        [TestCategory("TC-PAT-02b_2_1")]
        public async Task GetOverview_WithoutPeriod_ReturnsOldAndFutureAppointmentsSortedByStart()
        {
            var future = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start.AddYears(1));
            var old = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start.AddYears(-5), AppointmentStatus.Voltooid);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, Start);
            var jan = await AfsAppointmentsQueries.PatientIdAsync(Jan);

            var items = await _sut.GetOverviewAsync(jan, null, null, null);

            CollectionAssert.AreEqual(new[] { old, future }, items.Select(i => i.Id).ToArray());
        }
    }
}
