using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;
using Server.Utils;

namespace Server.Services
{
    /// <summary>
    /// Business logic for appointments: planning them automatically or manually (AFS-03, AFS-07),
    /// the appointments overview, cancelling (AFS-04a) and rescheduling (AFS-04b).
    /// </summary>
    /// <param name="repository">The repository used to create appointments and referrals.</param>
    /// <param name="planningService">The service responsible for finding an available specialist and time slot.</param>
    /// <param name="planningRepository">The repository used to retrieve patients and check specialist availability.</param>
    /// <param name="calculateService">The service used to calculate appointment end times.</param>
    /// <param name="claimService">The service used to administrate the claims flow</param>
    /// <param name="timeProvider">The clock; <see cref="TimeProvider.System"/> when omitted. Tests pass a fixed clock.</param>
    public class AppointmentService(
        IAppointmentRepository repository,
        IPlanningService planningService,
        IPlanningRepository planningRepository,
        ICalculateService calculateService,
        IClaimService claimService,
        TimeProvider? timeProvider = null) : IAppointmentService
    {
        private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        /// <summary>A patient who cancels less than this before the start pays the costs (interview 2, 14:45).</summary>
        private static readonly TimeSpan FreeCancellationPeriod = TimeSpan.FromHours(24);

        /// <summary>Roles that work with appointments: patients, specialists and hospital employees (not GPs or system administrators).</summary>
        private static readonly UserRole[] AppointmentRoles = [UserRole.Patient, UserRole.Specialist, UserRole.Ziekenhuismedewerker];

        /// <summary>Roles that may reschedule; patients may not (AFS-06, TC-AFS-06_3_3).</summary>
        private static readonly UserRole[] RescheduleRoles = [UserRole.Specialist, UserRole.Ziekenhuismedewerker];

        /// <summary>Default period of the overview: from 30 days ago until 90 days from today.</summary>
        private const int OverviewDaysBack = 30;
        private const int OverviewDaysAhead = 90;
        private const int MaxOverviewDays = 366;

        /// <summary>Message for an appointment that does not exist or that the user may not see.</summary>
        private const string AppointmentNotFound = "De afspraak bestaat niet.";

        /// <summary>Message for a time that cannot be planned when no more specific reason is known.</summary>
        private const string SlotUnavailableMessage =
            "Op dit tijdstip kan geen afspraak worden ingepland. Kies een ander tijdstip.";

        /// <summary>The current time in Dutch local time, the same time zone as the appointment times.</summary>
        private DateTime DutchNow =>
            TimeZoneInfo.ConvertTimeFromUtc(_timeProvider.GetUtcNow().UtcDateTime, DutchTimeZone);

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the authenticated user is not associated with a specialist.</exception>
        public async Task<List<Appointment>> GetAppointmentsForSpecialistAsync(int userId, DateOnly date)
        {
            var specialist = await GetSpecialistByUserIdAsync(userId);

            if (specialist == null)
                throw new KeyNotFoundException("De specialist bestaat niet.");

            return await repository.GetAppointmentsForSpecialistAsync(specialist.Id, date);
        }

        /// <inheritdoc />
        public async Task<List<AppointmentOverviewItemDTO>> GetAppointmentsAsync(int userId, UserRole role, DateTime? from, DateTime? to)
        {
            var now = DutchNow;
            var periodStart = from ?? now.Date.AddDays(-OverviewDaysBack);
            var periodEnd = to ?? now.Date.AddDays(OverviewDaysAhead + 1);

            if (periodEnd <= periodStart)
                throw new ArgumentException("De einddatum moet na de begindatum liggen.");
            if ((periodEnd - periodStart).TotalDays > MaxOverviewDays)
                throw new ArgumentException("Kies een periode van maximaal een jaar.");

            var (patientId, specialistId) = await GetOwnerFilterAsync(userId, role);
            // Appointment times are stored in UTC; the period comes from the user in Dutch time and so do the times that go back.
            var items = await repository.GetOverviewAsync(
                patientId, specialistId, ConvertDateTimeTo.UtcTime(periodStart), ConvertDateTimeTo.UtcTime(periodEnd));

            return items
                .Select(stored => stored with
                {
                    StartTime = ConvertDateTimeTo.DutchTime(stored.StartTime),
                    EndTime = ConvertDateTimeTo.DutchTime(stored.EndTime)
                })
                .Select(item =>
                {
                    var canChange = item.Status == nameof(AppointmentStatus.Ingepland) && item.StartTime > now;
                    return item with
                    {
                        CanCancel = canChange,
                        CanReschedule = canChange && role != UserRole.Patient,
                        CancellationIsLate = canChange && IsLateCancellation(role, item.StartTime, now)
                    };
                })
                .ToList();
        }

        /// <inheritdoc />
        public async Task<CancelAppointmentResultDTO> CancelAppointmentAsync(int appointmentId, int userId, UserRole role, bool confirmLateCancellation)
        {
            EnsureRoleIsAllowed(role, AppointmentRoles, "annuleren");

            var appointment = await repository.GetForChangeAsync(appointmentId)
                ?? throw new KeyNotFoundException(AppointmentNotFound);

            // Ownership is checked before the state, so a patient cannot find out anything about someone else's appointment.
            await EnsureUserOwnsAppointmentAsync(appointment, userId, role);

            var now = DutchNow;
            EnsureAppointmentCanBeChanged(appointment, now, "geannuleerd");

            var isLate = IsLateCancellation(role, ConvertDateTimeTo.DutchTime(appointment.StartTime), now);
            if (isLate && !confirmLateCancellation)
                throw new LateCancellationConfirmationRequiredException(
                    "Deze afspraak begint binnen 24 uur. Als u nu annuleert, komen de kosten van de afspraak voor uw eigen rekening. " +
                    "Bevestig de annulering om door te gaan.");

            // "TeLaatGeannuleerd" is the label DEC-04 uses to send the bill to the patient instead of the insurer (AC-DEC-04_3).
            appointment.Status = isLate ? AppointmentStatus.TeLaatGeannuleerd : AppointmentStatus.Geannuleerd;

            await repository.SaveChangesAsync();

            return new CancelAppointmentResultDTO(appointment.Id, appointment.Status.ToString(), isLate);
        }

        /// <inheritdoc />
        public async Task<List<AvailableSlotDTO>> GetAvailableSlotsAsync(int appointmentId, int userId, UserRole role)
        {
            var (appointment, now) = await GetAppointmentToRescheduleAsync(appointmentId, userId, role);

            var duration = appointment.EndTime - appointment.StartTime;
            var (windowStart, windowEnd) = PlanningService.GetPlanningWindow(now);
            var busy = await GetBusyIntervalsExceptAsync(appointment, windowStart, windowEnd);

            return PlanningService.GetPossibleStartTimes(windowStart, windowEnd, duration)
                .Where(start => start != ConvertDateTimeTo.DutchTime(appointment.StartTime) && !Overlaps(busy, start, start + duration))
                .Select(start => new AvailableSlotDTO(start, start + duration))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<RescheduleAppointmentResultDTO> RescheduleAppointmentAsync(int appointmentId, int userId, UserRole role, DateTime newStart)
        {
            var (appointment, now) = await GetAppointmentToRescheduleAsync(appointmentId, userId, role);

            newStart = ToDutchTime(newStart);
            var duration = appointment.EndTime - appointment.StartTime;
            var newEnd = newStart + duration;

            if (newStart <= now)
                throw new ArgumentException("Kies een tijdstip in de toekomst.");
            if (newStart == ConvertDateTimeTo.DutchTime(appointment.StartTime))
                throw new ArgumentException("De afspraak staat al op dit tijdstip.");
            var (windowStart, windowEnd) = PlanningService.GetPlanningWindow(now);
            if (newStart.Minute % 15 != 0 || newStart.Second != 0
                || !PlanningService.IsValidAppointmentTime(newStart, newEnd, windowStart, windowEnd))
                throw new ArgumentException(
                    "Kies een tijdslot vanaf morgen tot drie weken vooruit, op een werkdag tussen 09:00 en 17:00 en op een heel kwartier.");

            // Check and save in one transaction, so two overlapping reschedules at the same moment cannot both get through (AC-AFS-04b_2).
            return await repository.InSerializableTransactionAsync(async () =>
            {
                var busy = await GetBusyIntervalsExceptAsync(appointment, newStart, newEnd);
                if (Overlaps(busy, newStart, newEnd))
                    throw new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar.");

                // Stored in UTC, like every other appointment time; the answer goes back in Dutch time.
                appointment.StartTime = ConvertDateTimeTo.UtcTime(newStart);
                appointment.EndTime = ConvertDateTimeTo.UtcTime(newEnd);
                await repository.SaveChangesAsync();

                return new RescheduleAppointmentResultDTO(appointment.Id, newStart, newEnd);
            });
        }

        /// <summary>
        /// The appointment to reschedule, after checking that the user may move it and that it can still be moved.
        /// Only hospital employees and the specialist of the appointment may reschedule; patients may not (AFS-06, TC-AFS-06_3_3).
        /// </summary>
        private async Task<(Appointment Appointment, DateTime Now)> GetAppointmentToRescheduleAsync(int appointmentId, int userId, UserRole role)
        {
            EnsureRoleIsAllowed(role, RescheduleRoles, "verzetten");

            var appointment = await repository.GetForChangeAsync(appointmentId)
                ?? throw new KeyNotFoundException(AppointmentNotFound);

            await EnsureUserOwnsAppointmentAsync(appointment, userId, role);

            var now = DutchNow;
            EnsureAppointmentCanBeChanged(appointment, now, "verzet");
            return (appointment, now);
        }

        /// <summary>
        /// The busy times of the specialist (appointments and private calendar events) in the window,
        /// without the appointment that is being moved: it may overlap its own current time.
        /// </summary>
        private Task<List<(DateTime Start, DateTime End)>> GetBusyIntervalsExceptAsync(Appointment appointment, DateTime windowStart, DateTime windowEnd) =>
            planningRepository.GetBusyIntervalsExceptAsync(appointment.SpecialistId, appointment.Id, windowStart, windowEnd);

        /// <summary>
        /// Appointment times are stored in Dutch local time without a time zone. A time in UTC (with "Z") or with an offset
        /// is converted to Dutch time first; a time without a time zone is already Dutch time.
        /// </summary>
        private static DateTime ToDutchTime(DateTime time) => time.Kind switch
        {
            DateTimeKind.Utc => DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(time, DutchTimeZone), DateTimeKind.Unspecified),
            DateTimeKind.Local => DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(time.ToUniversalTime(), DutchTimeZone), DateTimeKind.Unspecified),
            _ => time
        };

        /// <summary>[start, end) overlaps a busy interval. Back-to-back appointments do not overlap.</summary>
        private static bool Overlaps(List<(DateTime Start, DateTime End)> busy, DateTime start, DateTime end) =>
            busy.Any(b => b.Start < end && b.End > start);

        /// <summary>A cancellation is late when a patient cancels less than 24 hours before the start. Others never pay.</summary>
        private static bool IsLateCancellation(UserRole role, DateTime start, DateTime now) =>
            role == UserRole.Patient && start - now < FreeCancellationPeriod;

        /// <summary>Throws when the role of the user may not do this with appointments, for example a GP who wants to cancel.</summary>
        /// <param name="role">The role of the logged-in user.</param>
        /// <param name="allowedRoles">The roles that may do it.</param>
        /// <param name="action">What the user wants to do, for the message: "bekijken", "annuleren" or "verzetten".</param>
        private static void EnsureRoleIsAllowed(UserRole role, UserRole[] allowedRoles, string action)
        {
            if (!allowedRoles.Contains(role))
                throw new UnauthorizedAccessException($"U heeft geen toegang om afspraken te {action}.");
        }

        /// <summary>
        /// Which appointments the user may see: a patient their own, a specialist their own, an employee all of them.
        /// </summary>
        private async Task<(int? PatientId, int? SpecialistId)> GetOwnerFilterAsync(int userId, UserRole role)
        {
            EnsureRoleIsAllowed(role, AppointmentRoles, "bekijken");

            return role switch
            {
                UserRole.Patient => (await repository.GetPatientIdByUserIdAsync(userId)
                    ?? throw new UnauthorizedAccessException("Er is geen patiënt gekoppeld aan dit account."), null),
                UserRole.Specialist => (null, (await planningRepository.GetSpecialistAsync(userId))?.Id
                    ?? throw new UnauthorizedAccessException("Er is geen specialist gekoppeld aan dit account.")),
                _ => (null, null)
            };
        }

        /// <summary>
        /// A patient and a specialist may only change their own appointments; a hospital employee every appointment.
        /// Someone else's appointment gives the same error as an id that does not exist (404 instead of 403),
        /// so nobody can find out which appointment ids exist by trying them (CR 2.5 / 6.1).
        /// </summary>
        private async Task EnsureUserOwnsAppointmentAsync(Appointment appointment, int userId, UserRole role)
        {
            var isOwner = role switch
            {
                UserRole.Patient => await repository.GetPatientIdByUserIdAsync(userId) == appointment.PatientId,
                UserRole.Specialist => (await planningRepository.GetSpecialistAsync(userId))?.Id == appointment.SpecialistId,
                _ => true
            };

            if (!isOwner)
                throw new KeyNotFoundException(AppointmentNotFound);
        }

        /// <summary>Only planned appointments that have not started yet can be cancelled or rescheduled.</summary>
        private static void EnsureAppointmentCanBeChanged(Appointment appointment, DateTime now, string action)
        {
            if (appointment.Status is AppointmentStatus.Geannuleerd or AppointmentStatus.TeLaatGeannuleerd)
                throw new AppointmentNotChangeableException("Deze afspraak is al geannuleerd.");

            if (appointment.Status != AppointmentStatus.Ingepland)
                throw new AppointmentNotChangeableException($"Deze afspraak kan niet meer worden {action}.");

            if (ConvertDateTimeTo.DutchTime(appointment.StartTime) <= now)
                throw new AppointmentNotChangeableException($"Een afspraak die al begonnen of geweest is, kan niet worden {action}.");
        }

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the specified patient does not exist in the database.</exception>
        /// <exception cref="SlotUnavailableException">Thrown when no suitable specialist or available time slot can be found.</exception>
        public async Task<Appointment> CreateAutomaticAppointment(AppointmentAutomaticRequestDTO dto)
        {
            var newDto = await planningService.SetSpecialistForAppointment(dto);

            var patient = await planningRepository.GetByIdAsync(dto.PatientId)
                ?? throw new KeyNotFoundException("De patiënt bestaat niet.");
            EnsureHasGeneralPractitioner(patient);

            return await repository.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = dto.PatientId,
                    SpecialistId = newDto.SpecialistId,
                    StartTime = ConvertDateTimeTo.UtcTime(newDto.StartTime),
                    EndTime = ConvertDateTimeTo.UtcTime(newDto.EndTime)
                },
                new CreateReferralRequestDTO
                {
                    PatientId = dto.PatientId,
                    GeneralPractitionerId = patient.GeneralPractitionerId!.Value,
                    Specialism = dto.Specialism!.Value,
                    PreferredSpecialistId = dto.PreferredSpecialistId,
                    Reason = dto.Reason,
                    Questionnaire = dto.Questionnaire,
                    Urgency = dto.Urgency,
                    TreatmentCode = dto.TreatmentCode
                });
        }

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the specified patient does not exist in the database.</exception>
        /// <exception cref="SlotUnavailableException">Thrown when the specialist is unavailable or the requested time slot is already occupied.</exception>
        public async Task<Appointment> CreateManualAppointment(CreateAppointmentWithReferralRequestDTO dto)
        {
            var patient = await planningRepository.GetByIdAsync(dto.PatientId) 
                ?? throw new KeyNotFoundException("De patiënt bestaat niet.");
            EnsureHasGeneralPractitioner(patient);

            DateTime startTime = DateTime.SpecifyKind(
                dto.StartTime,
                DateTimeKind.Unspecified);

            var endtime = await calculateService.CalculateAppointmentEndTime(startTime, dto.TreatmentCode);

            bool isAvailable = await planningService.IsSlotAvailableAsync(
                dto.SpecialistId!.Value,
                startTime,
                endtime);

            if (!isAvailable)
                throw new SlotUnavailableException(
                    await planningService.GetSlotUnavailableReasonAsync(dto.SpecialistId!.Value, startTime, endtime)
                    ?? SlotUnavailableMessage);

            return await repository.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = dto.PatientId,
                    SpecialistId = dto.SpecialistId!.Value,
                    StartTime = ConvertDateTimeTo.UtcTime(startTime),
                    EndTime = ConvertDateTimeTo.UtcTime(endtime)
                },
                new CreateReferralRequestDTO
                {
                    PatientId = dto.PatientId,
                    GeneralPractitionerId = patient.GeneralPractitionerId!.Value,
                    Specialism = dto.Specialism!.Value,
                    PreferredSpecialistId = dto.SpecialistId,
                    Reason = dto.Reason,
                    Questionnaire = dto.Questionnaire,
                    Urgency = dto.Urgency,
                    TreatmentCode = dto.TreatmentCode
                });
        }

        /// <inheritdoc />
        public async Task<Appointment> CreateManualAppointmentAsSpecialistAsync(int userId, CreateAppointmentWithReferralRequestDTO dto)
        {
            var specialist = await planningRepository.GetSpecialistAsync(userId)
                ?? throw new KeyNotFoundException("De specialist bestaat niet.");

            dto.SpecialistId = specialist.Id;
            dto.Specialism = specialist.Specialism;

            return await CreateManualAppointment(dto);
        }

        /// <inheritdoc />
        public async Task<string?> CheckManualAppointmentTimeAsync(int userId, DateTime startTime, string treatmentCode)
        {
            var specialist = await planningRepository.GetSpecialistAsync(userId)
                ?? throw new KeyNotFoundException("De specialist bestaat niet.");

            startTime = DateTime.SpecifyKind(startTime, DateTimeKind.Unspecified);
            var endTime = await calculateService.CalculateAppointmentEndTime(startTime, treatmentCode);

            if (await planningService.IsSlotAvailableAsync(specialist.Id, startTime, endTime))
                return null;

            return await planningService.GetSlotUnavailableReasonAsync(specialist.Id, startTime, endTime)
                ?? SlotUnavailableMessage;
        }

        /// <summary>
        /// An appointment comes with a referral, and a referral needs the patient's GP.
        /// Without one, saving would fail with a server error, so say what is wrong instead.
        /// </summary>
        /// <param name="patient">The patient the appointment is for.</param>
        /// <exception cref="ArgumentException">The patient has no GP.</exception>
        private static void EnsureHasGeneralPractitioner(Patient patient)
        {
            if (patient.GeneralPractitionerId is null)
                throw new ArgumentException(
                    "Deze patiënt heeft geen huisarts in het systeem. Een afspraak heeft een verwijzing nodig; vraag de administratie de huisarts toe te voegen.");
        }

        /// <inheritdoc />
        public async Task<Specialist?> GetSpecialistByUserIdAsync(int userId)
        {
            return await planningRepository.GetSpecialistAsync(userId);
        }

        /// <inheritdoc />
        public async Task UpdateAppointmentStatus(int userId, AppointmentUpdateStatusRequestDTO dto)
        {
            var exiAppointment = await repository.GetByIdWithReferralAsync(dto.AppointmentId);

            var specialist = await GetSpecialistByUserIdAsync(userId);

            if (exiAppointment == null || specialist == null)
                throw new KeyNotFoundException(message: "De afspraak die u probeert aan te passen, of de specialist die het probeert, bestaat niet.");

            if (exiAppointment.Patient.User == null || exiAppointment.Patient.UserId == null)
                throw new InvalidOperationException(message: "De patiënt waar u een afspraak voor probeert af te handelen, is nog niet geregistreerd in het systeem.");

            if (specialist.Id != exiAppointment.SpecialistId)
                throw new UnauthorizedAccessException(message: "U mag deze afspraak niet aanpassen.");

            if (exiAppointment.Status == AppointmentStatus.Voltooid ||
                exiAppointment.Status == AppointmentStatus.Geannuleerd ||
                exiAppointment.Status == AppointmentStatus.TeLaatGeannuleerd)
                throw new InvalidOperationException(message: "Het is niet toegestaan een voltooide, te laat geannuleerde of geannuleerde status aan te passen.");

            await repository.ExecuteInTransactionAsync(async () =>
            {
                var appointment = await repository.UpdateStatus(exiAppointment, dto.Status);

                if (appointment.Status == AppointmentStatus.Voltooid)
                {
                    await claimService.AddClaimLineAsync(appointment.Id);
                }
            });
        }
    }
}
