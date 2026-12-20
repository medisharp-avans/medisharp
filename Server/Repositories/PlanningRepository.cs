using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    /// <summary>
    /// Provides data access operations for planning, including patient and specialist lookups
    /// and availability checks using internal appointments and external calendar events.
    /// </summary>
    /// <param name="context">The database context used to access planning-related data.</param>
    public class PlanningRepository(AppDbContext context) : Repository<Patient>(context), IPlanningRepository
    {
        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        /// <inheritdoc />
        public async Task<List<PlanningResponseDTO>> GetAllPatientsAsync()
        {
            return await _context.Patients
                .Select(p => new PlanningResponseDTO
                {
                    patientId = p.Id,
                    patientFullName = Patient.FormatDisplayName(p.FirstName, p.NamePrefix, p.LastName,
                        p.User!.FirstName, p.User!.LastName),
                    Bsn = p.Bsn,
                    // A linked account holds the current email; otherwise use the contact email from the referral.
                    Email = p.User != null ? p.User.Email : p.Email,
                    PhoneNumber = p.PhoneNumber,
                    Address = p.Address,
                    PostalCode = p.PostalCode,
                    HouseNumber = p.HouseNumber,
                    City = p.City,
                })
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<List<TreatmentCode>> GetCodesBySpecialism(string spec)
        {
            if (!Enum.TryParse<Specialism>(spec, true, out var parsed))
                return [];

            return await _context.TreatmentCodes
                .Where(t => t.Specialism == parsed && t.IsActive)
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<List<PlanningResponseDTO>> GetSpecialistsBySpecialism(string spec)
        {
            if (!Enum.TryParse<Specialism>(spec, true, out var parsed))
                return [];

            var specialists = await GetSpecialistOptionsAsync(parsed, CancellationToken.None);
            return specialists.Select(specialist => new PlanningResponseDTO
            {
                SpecialistId = specialist.Id,
                SpecialistFullName = specialist.Name,
                Specialism = parsed.ToString()
            }).ToList();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<SpecialistOptionDTO>> GetSpecialistOptionsAsync(
            Specialism specialism, CancellationToken cancellationToken) =>
            await SpecialistsIn(specialism)
                .Select(specialist => new SpecialistOptionDTO(specialist.Id,
                    specialist.User.FirstName + " " + specialist.User.LastName))
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        public async Task<IReadOnlyList<Specialist>> GetSpecialistsForReferralAsync(
            Specialism specialism, CancellationToken cancellationToken) =>
            await SpecialistsIn(specialism).ToListAsync(cancellationToken);

        private IQueryable<Specialist> SpecialistsIn(Specialism specialism) =>
            _context.Specialists.AsNoTracking().Where(s => s.Specialism == specialism).OrderBy(s => s.Id);

        /// <inheritdoc />
        public async Task<bool> HasOverlapAsync(
            int specialistId,
            DateTime start,
            DateTime end)
        {
            var busyIntervals = await GetBusyIntervalsAsync(
                specialistId, start, end);

            return busyIntervals.Any(busy =>
                busy.Start < end && busy.End > start);
        }

        /// <inheritdoc />
        public async Task<List<(DateTime Start, DateTime End)>> GetBusyIntervalsAsync(
            int specialistId,
            DateTime windowStart,
            DateTime windowEnd)
        {
            var appointments = await GetAppointmentIntervalsAsync(
                specialistId, windowStart, windowEnd);

            var externalEvents = await GetExternalCalendarIntervalsAsync(
                specialistId, windowStart, windowEnd);

            return [.. appointments, .. externalEvents];
        }

        /// <inheritdoc />
        public async Task<List<(DateTime Start, DateTime End)>> GetBusyIntervalsExceptAsync(
            int specialistId,
            int excludedAppointmentId,
            DateTime windowStart,
            DateTime windowEnd)
        {
            var appointments = await GetAppointmentIntervalsAsync(
                specialistId, windowStart, windowEnd, excludedAppointmentId);

            var externalEvents = await GetExternalCalendarIntervalsAsync(
                specialistId, windowStart, windowEnd);

            return appointments.Concat(externalEvents).ToList();
        }

        /// <inheritdoc />
        public async Task<Specialist?> GetSpecialistAsync(int userId)
        {
            return await _context.Specialists.FirstOrDefaultAsync(x => x.UserId == userId);
        }

        /// <summary>
        /// Retrieves the intervals of non-cancelled appointments for a specialist
        /// that overlap with the specified search window.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist.</param>
        /// <param name="windowStart">The start of the search window in local time.</param>
        /// <param name="windowEnd">The end of the search window in local time.</param>
        /// <param name="excludedAppointmentId">An appointment that does not count as busy (the one being rescheduled), or <c>null</c>.</param>
        /// <returns>A list of appointment intervals represented by <c>(Start, End)</c> tuples.</returns>
        private async Task<List<(DateTime Start, DateTime End)>> GetAppointmentIntervalsAsync(
            int specialistId,
            DateTime windowStart,
            DateTime windowEnd,
            int? excludedAppointmentId = null)
        {
            var appointments = await _context.Appointments
                .Where(a => a.SpecialistId == specialistId
                    && a.Id != excludedAppointmentId
                    && a.Status != AppointmentStatus.Geannuleerd
                    && a.Status != AppointmentStatus.TeLaatGeannuleerd
                    && a.StartTime < windowEnd
                    && a.EndTime > windowStart)
                .Select(a => new
                {
                    a.StartTime,
                    a.EndTime
                })
                .ToListAsync();

            return [.. appointments.Select(a => (a.StartTime, a.EndTime))];
        }

        /// <summary>
        /// Retrieves external calendar event intervals for a specialist that overlap with the specified search window.
        /// Converts the Dutch local search window to UTC for the database query and converts the retrieved events back to Dutch local time.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist.</param>
        /// <param name="windowStart">The start of the search window in Dutch local time.</param>
        /// <param name="windowEnd">The end of the search window in Dutch local time.</param>
        /// <returns>A list of external calendar event intervals represented by <c>(Start, End)</c> tuples in Dutch local time.</returns>
        private async Task<List<(DateTime Start, DateTime End)>> GetExternalCalendarIntervalsAsync(
            int specialistId,
            DateTime windowStart,
            DateTime windowEnd)
        {
            // Convert Dutch local time to UTC.
            var windowStartUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(windowStart, DateTimeKind.Unspecified), DutchTimeZone);

            var windowEndUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(windowEnd, DateTimeKind.Unspecified), DutchTimeZone);

            var externalEvents = await _context.ExternalCalendarEvents
                .Where(e => e.SpecialistId == specialistId
                    && e.StartUtc < windowEndUtc
                    && e.EndUtc > windowStartUtc)
                .Select(e => new { e.StartUtc, e.EndUtc })
                .ToListAsync();

            // Convert UTC events back to Dutch local time.
            return [.. externalEvents.Select(e =>
            {
                var startLocal = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.SpecifyKind(e.StartUtc, DateTimeKind.Utc), DutchTimeZone);

                var endLocal = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.SpecifyKind(e.EndUtc, DateTimeKind.Utc), DutchTimeZone);

                return (startLocal, endLocal);
            })];
        }
    }
}
