using System.Globalization;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    /// <summary>
    /// Provides planning functionality for retrieving patients and specialists
    /// and finding available appointment time slots.
    /// </summary>
    /// <param name="repository">The repository used to retrieve planning data and specialist availability.</param>
    /// <param name="calculateService">The service used to calculate appointment durations.</param>
    /// <param name="agendaService">The service that verifies external availability for periods outside the local cache.</param>
    /// <param name="auditService">The service used to write audit log entries.</param>
    public class PlanningService(
        IPlanningRepository repository,
        ICalculateService calculateService,
        IAgendaService agendaService,
        IAuditService auditService) : IPlanningService
    {
        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        /// <summary>Dates in messages for the user are written in Dutch, whatever the server's culture.</summary>
        private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

        /// <summary>Appointments are planned from tomorrow until this many days later: about three weeks (interview 2).</summary>
        public const int PlanningWindowDays = 21;

        /// <inheritdoc />
        public async Task<List<PlanningResponseDTO>> GetPatientsAsync()
        {
            var patients = await repository.GetAllPatientsAsync();
            if (patients == null) throw new ArgumentNullException(nameof(patients));
            await auditService.LogViewAsync(nameof(Patient), details: $"Patiëntenlijst ({patients.Count} patiënten)");
            return patients;
        }

        /// <inheritdoc />
        public async Task<List<TreatmentCode>> GetCodesBySpecialist(string spec)
        {
            return await repository.GetCodesBySpecialism(spec);
        }

        /// <inheritdoc />
        public async Task<List<PlanningResponseDTO>> GetSpecialistsBySpecialism(string spec)
        {
            return await repository.GetSpecialistsBySpecialism(spec);
        }

        /// <inheritdoc />
        public async Task<Specialist?> GetSpecialismByUserId(int userId)
        {
            return await repository.GetSpecialistAsync(userId);
        }

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the specified treatment code does not exist.</exception>
        /// <exception cref="SlotUnavailableException">Thrown when no suitable specialist or available time slot is found within the three-week search window.</exception>
        public async Task<SpecialistAppointmentDTO> SetSpecialistForAppointment(AppointmentAutomaticRequestDTO dto)
        {
            // Step 1: Determine the exact appointment duration based on the treatment code's quarter-hour units.
            // Throws KeyNotFoundException if the treatment code does not exist.
            var duration = await GetDurationAsync(dto.TreatmentCode);

            // Step 2: Build the ordered list of candidate specialists.
            // Priority rule: If a preferred specialist is specified, evaluate their entire 3-week window first.
            // If none is provided or no slot is available, fall back to all other specialists in the requested specialism.
            var candidateSpecialistIds = new List<int>();

            if (dto.PreferredSpecialistId.HasValue)
            {
                candidateSpecialistIds.Add(dto.PreferredSpecialistId.Value);
            }

            // Specialism is optional: without it, only the preferred specialist is a candidate.
            if (dto.Specialism is { } specialism)
            {
                var ids = await GetSpecialistIdsAsync(specialism);
                candidateSpecialistIds.AddRange(ids.Where(id => id != dto.PreferredSpecialistId));
            }

            // Step 3: Define the 3-week (21-day) search window starting tomorrow at 00:00 Dutch local time.
            var (windowStart, windowEnd) = GetPlanningWindow(
                TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone));

            // Step 4: Iterate through candidate specialists in priority order and return the earliest valid slot found.
            foreach (var specialistId in candidateSpecialistIds)
            {
                var slot = await FindFirstAvailableSlotAsync(specialistId, windowStart, windowEnd, duration);
                if (slot != null)
                {
                    return slot;
                }
            }

            // Step 5: No specialist had an open slot within the 3-week window.
            throw new SlotUnavailableException(
                "Geen beschikbare specialist gevonden binnen de termijn van 3 weken.");
        }

        /// <inheritdoc />
        public async Task<SpecialistAppointmentDTO?> FindSlotForReferralAsync(
            Referral referral, CancellationToken cancellationToken)
        {
            var specialists = await repository.GetSpecialistsForReferralAsync(referral.Specialism, cancellationToken);
            if (specialists.Count == 0) return null;

            var duration = await GetDurationAsync(referral.TreatmentCode);
            if (duration <= TimeSpan.Zero || duration > TimeSpan.FromHours(8)) return null;

            // Appointment times are stored in Dutch local time. Day 21 includes the time of receipt.
            var receivedAt = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(referral.CreatedAt, DateTimeKind.Utc), DutchTimeZone);
            var afterDeadline = receivedAt.AddDays(Referral.SchedulingTargetDays).AddTicks(1);
            var tomorrow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date.AddDays(1);

            var preferredSpecialistId = referral.PreferredSpecialistId;
            if (tomorrow < afterDeadline)
            {
                var preferred = specialists.FirstOrDefault(s => s.Id == preferredSpecialistId);
                if (preferred is not null)
                {
                    var preferredSlot = await FindFirstAvailableSlotAsync(preferred.Id, tomorrow, afterDeadline,
                        duration, preferred, cancellationToken);
                    if (preferredSlot is not null) return preferredSlot;
                }

                var slot = await FindEarliestSlotAsync(specialists.Where(s => s.Id != preferredSpecialistId),
                    tomorrow, afterDeadline, duration, cancellationToken);
                if (slot is not null) return slot;
            }

            // Search consecutive bounded windows without placing a limit on the booking date.
            var windowStart = afterDeadline > tomorrow ? afterDeadline : tomorrow;
            while (windowStart.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                windowStart = windowStart.Date.AddDays(1);

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var windowEnd = windowStart.Date.AddDays(Referral.SchedulingTargetDays);
                var slot = await FindEarliestSlotAsync(specialists, windowStart, windowEnd, duration, cancellationToken);
                if (slot is not null) return slot;
                windowStart = windowEnd;
            }
        }

        private async Task<int[]> GetSpecialistIdsAsync(Specialism specialism) =>
            (await repository.GetSpecialistsBySpecialism(specialism.ToString()))
                .Select(specialist => specialist.SpecialistId).OfType<int>().Distinct().ToArray();

        private async Task<TimeSpan> GetDurationAsync(string treatmentCode)
        {
            var reference = DateTime.Today;
            return await calculateService.CalculateAppointmentEndTime(reference, treatmentCode) - reference;
        }

        private async Task<SpecialistAppointmentDTO?> FindEarliestSlotAsync(
            IEnumerable<Specialist> specialists, DateTime windowStart, DateTime windowEnd, TimeSpan duration,
            CancellationToken cancellationToken)
        {
            SpecialistAppointmentDTO? earliest = null;
            foreach (var specialist in specialists)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var slot = await FindFirstAvailableSlotAsync(specialist.Id, windowStart, earliest?.StartTime ?? windowEnd,
                    duration, specialist, cancellationToken);
                if (slot is not null) earliest = slot;
            }

            return earliest;
        }

        /// <summary>
        /// Searches for the earliest available appointment time for a specific specialist.
        /// Only weekdays between 09:00 and 17:00 are considered, using 15-minute increments.
        /// The entire appointment duration must fit within working hours and must not overlap
        /// with existing appointments or external calendar events.
        /// </summary>
        /// <param name="specialistId">The ID of the specialist whose availability is being checked.</param>
        /// <param name="windowStart">The start of the search window in Dutch local time.</param>
        /// <param name="windowEnd">The end of the search window in Dutch local time.</param>
        /// <param name="duration">The required duration of the appointment.</param>
        /// <param name="connection">Calendar information for automatic planning of a referral.</param>
        /// <param name="cancellationToken">Cancels a calendar request.</param>
        /// <returns>
        /// A <see cref="SpecialistAppointmentDTO"/> containing the earliest available time slot,
        /// or <see langword="null"/> if no suitable slot is found.
        /// </returns>
        private async Task<SpecialistAppointmentDTO?> FindFirstAvailableSlotAsync(
            int specialistId,
            DateTime windowStart,
            DateTime windowEnd,
            TimeSpan duration,
            Specialist? connection = null,
            CancellationToken cancellationToken = default)
        {
            if (windowEnd <= windowStart) return null;

            // A slot starting before the cutoff can end later that workday.
            var busyUntil = windowEnd.TimeOfDay == TimeSpan.Zero ? windowEnd : windowEnd.Date.AddDays(1);
            var busyIntervals = await repository.GetBusyIntervalsAsync(specialistId, windowStart, busyUntil);
            if (string.IsNullOrEmpty(connection?.EncryptedIcalUrl))
                return FindFreeSlot(specialistId, windowStart, windowEnd, duration, busyIntervals);

            var coveredUntilUtc = connection.LastSyncedUtc?.Date.AddMonths(CalendarSyncService.StandardSyncMonths);
            var requiredUntilUtc = TimeZoneInfo.ConvertTimeToUtc(busyUntil, DutchTimeZone);
            if (coveredUntilUtc >= requiredUntilUtc)
                return FindFreeSlot(specialistId, windowStart, windowEnd, duration, busyIntervals);

            var requiredFromUtc = TimeZoneInfo.ConvertTimeToUtc(windowStart, DutchTimeZone);
            if (coveredUntilUtc is DateTime coveredUntil && coveredUntil > requiredFromUtc)
            {
                var cachedUntil = TimeZoneInfo.ConvertTimeFromUtc(coveredUntil, DutchTimeZone);
                var cachedSlot = FindFreeSlot(specialistId, windowStart, windowEnd, duration, busyIntervals, cachedUntil);
                if (cachedSlot is not null) return cachedSlot;
                requiredFromUtc = coveredUntil;
            }

            var external = await agendaService.GetConfirmedBusyIntervalsAsync(connection, requiredFromUtc,
                requiredUntilUtc, cancellationToken);
            if (external is null) throw new ExternalCalendarUnavailableException();

            busyIntervals.AddRange(external.Select(interval => (
                TimeZoneInfo.ConvertTimeFromUtc(interval.Start, DutchTimeZone),
                TimeZoneInfo.ConvertTimeFromUtc(interval.End, DutchTimeZone))));
            return FindFreeSlot(specialistId, windowStart, windowEnd, duration, busyIntervals);
        }

        private static SpecialistAppointmentDTO? FindFreeSlot(
            int specialistId, DateTime windowStart, DateTime windowEnd, TimeSpan duration,
            IReadOnlyList<(DateTime Start, DateTime End)> busyIntervals, DateTime? coveredUntil = null)
        {
            for (var currentDay = windowStart.Date; currentDay < windowEnd; currentDay = currentDay.AddDays(1))
            {
                // Skip weekends: appointments can only be scheduled Monday through Friday.
                if (currentDay.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    continue;

                // Define working hours for the current day (09:00 to 17:00).
                var workStart = currentDay.AddHours(9);
                var workEnd = currentDay.AddHours(17);

                var candidateStart = workStart;

                // Slide through the workday in 15-minute steps.
                // Ensure the full appointment (including its end time) finishes at or before 17:00.
                while (candidateStart + duration <= workEnd)
                {
                    var candidateEnd = candidateStart + duration;

                    // Standard interval-overlap check: [A_start, A_end) overlaps [B_start, B_end) iff A_start < B_end && A_end > B_start.
                    // This catches all conflict cases:
                    // 1. Candidate starts inside an existing event.
                    // 2. Candidate starts while free, but its end time spills over into the start of a later event.
                    // 3. Candidate completely envelops a shorter existing event.
                    // Back-to-back events (e.g., busy ends at 10:30 and candidate starts at 10:30) do NOT conflict.
                    bool isValidTime = (coveredUntil is null || candidateEnd <= coveredUntil) && IsValidAppointmentTime(
                        candidateStart,
                        candidateEnd,
                        windowStart,
                        windowEnd);

                    bool hasConflict = busyIntervals.Any(busy =>
                        busy.Start < candidateEnd && busy.End > candidateStart);

                    if (isValidTime && !hasConflict)
                    {
                        return new SpecialistAppointmentDTO
                        {
                            SpecialistId = specialistId,
                            StartTime = candidateStart,
                            EndTime = candidateEnd
                        };
                    }

                    // Advance to the next 15-minute slot.
                    candidateStart = candidateStart.AddMinutes(15);
                }
            }

            return null;
        }

        /// <inheritdoc />
        public async Task<bool> IsSlotAvailableAsync(
            int specialistId,
            DateTime startTime,
            DateTime endTime)
        {
            var (windowStart, windowEnd) = GetPlanningWindow(
                TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone));

            if (!IsValidAppointmentTime(startTime, endTime, windowStart, windowEnd))
                return false;

            return !await repository.HasOverlapAsync(
                specialistId,
                startTime,
                endTime);
        }

        /// <inheritdoc />
        public async Task<string?> GetSlotUnavailableReasonAsync(
            int specialistId,
            DateTime startTime,
            DateTime endTime)
        {
            var (windowStart, windowEnd) = GetPlanningWindow(
                TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone));

            var reason = DescribeInvalidAppointmentTime(startTime, endTime, windowStart, windowEnd);
            if (reason != null)
                return reason;

            return await repository.HasOverlapAsync(specialistId, startTime, endTime)
                ? string.Format(Dutch, "U bent op {0:dddd d MMMM} tussen {0:HH:mm} en {1:HH:mm} niet beschikbaar: ", startTime, endTime)
                    + "er staat al een afspraak of u bent afwezig. Kies een ander tijdstip."
                : null;
        }

        /// <summary>
        /// Explains which planning rule an appointment time breaks; the counterpart of <see cref="IsValidAppointmentTime"/>.
        /// </summary>
        /// <param name="startTime">The requested appointment start time.</param>
        /// <param name="endTime">The requested appointment end time.</param>
        /// <param name="windowStart">The beginning of the planning period.</param>
        /// <param name="windowEnd">The end of the planning period.</param>
        /// <returns>The reason in Dutch, or <see langword="null"/> when the time follows all rules.</returns>
        public static string? DescribeInvalidAppointmentTime(
            DateTime startTime,
            DateTime endTime,
            DateTime windowStart,
            DateTime windowEnd)
        {
            if (startTime < windowStart)
                return "Een afspraak kan pas vanaf morgen worden ingepland. Kies een latere datum.";

            if (startTime >= windowEnd)
                return string.Format(Dutch, "Een afspraak kan maximaal drie weken vooruit worden ingepland, tot en met {0:dddd d MMMM}. Kies een eerdere datum.", windowEnd.AddDays(-1));

            if (startTime.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return "Afspraken kunnen alleen op werkdagen (maandag tot en met vrijdag). Kies een andere dag.";

            if (startTime.TimeOfDay < TimeSpan.FromHours(9) || startTime.TimeOfDay >= TimeSpan.FromHours(17))
                return "Kies een starttijd tussen 09:00 en 17:00.";

            if (endTime <= startTime || endTime.Date != startTime.Date || endTime.TimeOfDay > TimeSpan.FromHours(17))
                return $"Deze behandeling duurt {(int)(endTime - startTime).TotalMinutes} minuten en zou tot {endTime:HH:mm} lopen. "
                    + $"De afspraak moet om 17:00 klaar zijn, dus begin uiterlijk om {startTime.Date.AddHours(17) - (endTime - startTime):HH:mm}.";

            return null;
        }

        /// <summary>
        /// The planning period: from tomorrow 00:00 until <see cref="PlanningWindowDays"/> days later (Dutch local time).
        /// Planning (AFS-03/AFS-07) and rescheduling (AFS-04b) use the same period.
        /// </summary>
        /// <param name="dutchNow">The current time in Dutch local time.</param>
        /// <returns>The start (inclusive) and end (exclusive) of the planning period.</returns>
        public static (DateTime Start, DateTime End) GetPlanningWindow(DateTime dutchNow)
        {
            var start = dutchNow.Date.AddDays(1);
            return (start, start.AddDays(PlanningWindowDays));
        }

        /// <summary>
        /// All start times in the planning period, in steps of 15 minutes, at which an appointment of
        /// <paramref name="duration"/> fits on a weekday between 09:00 and 17:00.
        /// </summary>
        /// <param name="windowStart">The beginning of the planning period.</param>
        /// <param name="windowEnd">The end of the planning period.</param>
        /// <param name="duration">The duration of the appointment.</param>
        /// <returns>The possible start times, earliest first. Busy times are not taken into account.</returns>
        public static IEnumerable<DateTime> GetPossibleStartTimes(DateTime windowStart, DateTime windowEnd, TimeSpan duration)
        {
            for (var start = windowStart; start < windowEnd; start = start.AddMinutes(15))
            {
                if (IsValidAppointmentTime(start, start + duration, windowStart, windowEnd))
                    yield return start;
            }
        }

        /// <summary>
        /// Checks whether an appointment fits within the allowed planning period and working hours.
        /// </summary>
        /// <param name="startTime">The requested appointment start time.</param>
        /// <param name="endTime">The requested appointment end time.</param>
        /// <param name="windowStart">The beginning of the planning period.</param>
        /// <param name="windowEnd">The end of the planning period.</param>
        /// <returns><c>true</c> if the appointment follows all time restrictions; otherwise, <c>false</c>.</returns>
        public static bool IsValidAppointmentTime(
            DateTime startTime,
            DateTime endTime,
            DateTime windowStart,
            DateTime windowEnd)
        {
            // The appointment must be at least one day in the future
            // and within the three-week planning period.
            if (startTime < windowStart || startTime >= windowEnd)
                return false;

            // The appointment must have a valid duration and end on the same day.
            if (endTime <= startTime || startTime.Date != endTime.Date)
                return false;

            // Appointments can only be scheduled Monday through Friday.
            if (startTime.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return false;

            // The appointment must start between 09:00 and 17:00.
            var workStart = startTime.Date.AddHours(9);
            var workEnd = startTime.Date.AddHours(17);

            if (startTime < workStart || startTime >= workEnd || endTime > workEnd)
                return false;

            return true;
        }
    }
}
