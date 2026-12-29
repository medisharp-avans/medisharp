using Microsoft.Data.SqlClient;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Repositories.Interfaces;

namespace Server.Repositories.Appointments
{
    public class AppointmentRepository(AppDbContext context) : Repository<Appointment>(context), IAppointmentRepository
    {
        // SQL Server: 2601 = unique index geschonden, 2627 = unique constraint geschonden
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        // 1205 = deadlock: two serializable transactions wanted the same time slot; one of them is stopped.
        private const int Deadlock = 1205;

        /// <inheritdoc />
        public async Task<List<Appointment>> GetAppointmentsForSpecialistAsync(int specialistId, DateOnly date)
        {
            var startOfDay = ConvertDateTimeTo.UtcTime(
                date.ToDateTime(TimeOnly.MinValue));

            var startOfNextDay = ConvertDateTimeTo.UtcTime(
                date.AddDays(1).ToDateTime(TimeOnly.MinValue));

            var appointments = await _dbSet
                .AsNoTracking()
                .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                .Where(a =>
                    a.SpecialistId == specialistId &&
                    a.StartTime >= startOfDay &&
                    a.StartTime < startOfNextDay)
                .OrderBy(a => a.StartTime)
                .ToListAsync();

            foreach (var appointment in appointments)
            {
                appointment.StartTime = ConvertDateTimeTo.DutchTime(appointment.StartTime);
                appointment.EndTime = ConvertDateTimeTo.DutchTime(appointment.EndTime);
            }

            return appointments;
        }

        /// <inheritdoc />
        public async Task RecordExternalCalendarUnavailableAsync(int referralId, CancellationToken cancellationToken)
        {
            await _context.Referrals.Where(r => r.Id == referralId && r.Status == ReferralStatus.Open)
                .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.SchedulingIssue,
                    Referral.ExternalCalendarUnavailableIssue), cancellationToken);
        }

        /// <inheritdoc />
        public async Task<PagedResult<OverdueReferralAppointmentDTO>> GetOverdueReferralAppointmentsAsync(PagedQuery query,
            CancellationToken cancellationToken)
        {
            // Referral timestamps and appointment times are UTC, while the target is in Dutch wall-clock time.
            var overdue = _context.Appointments.AsNoTracking()
                .Where(a => a.IsAutoScheduled && a.Status == AppointmentStatus.Ingepland && a.ReferralId != null)
                .Select(a => new
                {
                    Appointment = a,
                    ReceivedAt = EF.Functions.AtTimeZone(EF.Functions.AtTimeZone(a.Referral!.CreatedAt, "UTC"),
                        "W. Europe Standard Time"),
                    StartsAt = EF.Functions.AtTimeZone(EF.Functions.AtTimeZone(a.StartTime, "UTC"),
                        "W. Europe Standard Time")
                })
                .Select(row => new
                {
                    row.Appointment,
                    row.StartsAt,
                    DeadlineDate = row.ReceivedAt.Date.AddDays(Referral.SchedulingTargetDays),
                    DeadlineTime = row.ReceivedAt.TimeOfDay
                })
                .Where(row => row.StartsAt.Date > row.DeadlineDate ||
                    (row.StartsAt.Date == row.DeadlineDate &&
                        row.StartsAt.TimeOfDay > row.DeadlineTime));

            var page = new PagedResult<OverdueReferralAppointmentDTO>
            {
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = await overdue.CountAsync(cancellationToken)
            };
            var skip = (query.Page - 1L) * query.PageSize;
            if (skip >= page.TotalCount)
                return page;

            page.Items = await overdue
                .OrderBy(row => row.Appointment.StartTime).ThenBy(row => row.Appointment.Id)
                .Skip((int)skip).Take(query.PageSize)
                .Select(row => new OverdueReferralAppointmentDTO(
                    row.Appointment.ReferralId!.Value,
                    Patient.FormatDisplayName(row.Appointment.Patient.FirstName, row.Appointment.Patient.NamePrefix, row.Appointment.Patient.LastName,
                        row.Appointment.Patient.User!.FirstName, row.Appointment.Patient.User!.NamePrefix, row.Appointment.Patient.User!.LastName) ?? "",
                    row.Appointment.Referral!.Specialism, row.Appointment.StartTime))
                .ToListAsync(cancellationToken);

            page.Items = [.. page.Items.Select(item => item with { StartTime = ConvertDateTimeTo.DutchTime(item.StartTime) })];

            return page;
        }

        /// <inheritdoc />
        public Task<Appointment> CreateAsync(CreateAppointmentDTO dto) =>
            SaveNewAppointmentAsync(dto, null, CancellationToken.None);

        /// <inheritdoc />
        public Task<Appointment> CreateForReferralAsync(Referral referral, SpecialistAppointmentDTO slot,
            CancellationToken cancellationToken = default) =>
            SaveNewAppointmentAsync(new CreateAppointmentDTO
            {
                PatientId = referral.PatientId,
                SpecialistId = slot.SpecialistId,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                TreatmentCode = referral.TreatmentCode
            }, referral, cancellationToken);

        private async Task<Appointment> SaveNewAppointmentAsync(CreateAppointmentDTO dto, Referral? referral,
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(dto.TreatmentCode);

            var previousStatus = referral?.Status;
            var previousIssue = referral?.SchedulingIssue;
            var appointment = new Appointment
            {
                PatientId = dto.PatientId,
                SpecialistId = dto.SpecialistId,
                StartTime = dto.StartTime,
                EndTime = dto.EndTime,
                Status = AppointmentStatus.Ingepland,
                TreatmentCode = dto.TreatmentCode,
                Referral = referral,
                IsAutoScheduled = referral is not null
            };

            if (referral is not null)
            {
                referral.Status = ReferralStatus.Ingepland;
                referral.SchedulingIssue = null;
                _context.Entry(referral).Property(r => r.SchedulingIssue).IsModified = true;
            }

            _context.Appointments.Add(appointment);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (IsUniqueViolation(ex) || IsDeadlock(ex))
            {
                _context.Entry(appointment).State = EntityState.Detached;
                if (referral is not null)
                {
                    referral.Status = previousStatus!.Value;
                    referral.SchedulingIssue = previousIssue;
                    _context.Entry(referral).State = EntityState.Unchanged;
                }
                throw new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar.", ex);
            }

            return await _context.Appointments
                .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                .Include(a => a.Specialist)
                    .ThenInclude(s => s.User)
                .SingleAsync(a => a.Id == appointment.Id);
        }

        /// <inheritdoc />
        public async Task<Appointment?> GetByIdWithReferralAsync(int id)
        {
            return await _dbSet
                .Include(a => a.Referral)
                .Include(a => a.Patient.User)
                .FirstOrDefaultAsync(a => a.Id == id);
        }

        /// <inheritdoc />
        public async Task<Appointment> UpdateStatus(Appointment appointment, AppointmentStatus status)
        {

            appointment.Status = status;

            if(appointment.ReferralId != null)
            {
                appointment.Referral!.Status = ReferralStatus.Afgerond;
            }

            await _context.SaveChangesAsync();

            return appointment;
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
        public Task<Appointment?> GetForChangeAsync(int id) =>
            _context.Appointments
                .Include(a => a.TreatmentCodeDetails)
                .Include(a => a.Patient)
                    .ThenInclude(p => p!.User)
                .Include(a => a.Specialist)
                    .ThenInclude(s => s!.User)
                .FirstOrDefaultAsync(a => a.Id == id);

        /// <inheritdoc />
        public Task<int?> GetPatientIdByUserIdAsync(int userId) =>
            _context.Patients
                .Where(p => p.UserId == userId)
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync();

        /// <inheritdoc />
        public Task<List<AppointmentOverviewItemDTO>> GetOverviewAsync(int? patientId, int? specialistId, DateTime? from, DateTime? to)
        {
            var query = _context.Appointments.AsNoTracking();

            if (from.HasValue)
                query = query.Where(a => a.StartTime >= from.Value);

            if (to.HasValue)
                query = query.Where(a => a.StartTime < to.Value);

            if (patientId.HasValue)
                query = query.Where(a => a.PatientId == patientId.Value);

            if (specialistId.HasValue)
                query = query.Where(a => a.SpecialistId == specialistId.Value);

            return query
                .OrderBy(a => a.StartTime)
                .ThenBy(a => a.Id)
                .Select(a => new AppointmentOverviewItemDTO
                {
                    Id = a.Id,
                    StartTime = a.StartTime,
                    EndTime = a.EndTime,
                    Status = a.Status.ToString(),
                    PatientName = Patient.FormatDisplayName(a.Patient.FirstName, a.Patient.NamePrefix, a.Patient.LastName,
                        a.Patient.User!.FirstName, a.Patient.User!.NamePrefix, a.Patient.User!.LastName) ?? "",
                    SpecialistName = a.Specialist.User.FirstName + " " + (a.Specialist.User.NamePrefix == null ? "" : a.Specialist.User.NamePrefix + " ") + a.Specialist.User.LastName,
                    Specialism = a.Specialist.Specialism.ToString()
                })
                .ToListAsync();
        }

        /// <summary>
        /// Saves the changes of the tracked appointments, such as a new status (AFS-04a) or new times (AFS-04b).
        /// A late cancellation is stored as "TeLaatGeannuleerd", which DEC-04 uses for the invoice (AC-DEC-04_3).
        /// When saving fails, nothing is saved and the half-done changes are forgotten, so the original appointment stays as it was.
        /// </summary>
        /// <exception cref="AppointmentNotChangeableException">The appointment was changed by someone else after it was read.</exception>
        /// <exception cref="SlotUnavailableException">The time slot was just taken by another appointment of the same specialist.</exception>
        public override async Task SaveChangesAsync()
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                // The status changed after it was read, for example because someone else cancelled it at the same time.
                _context.ChangeTracker.Clear();
                throw new AppointmentNotChangeableException(
                    "Deze afspraak is net door iemand anders gewijzigd. Vernieuw de pagina en probeer het opnieuw.", ex);
            }
            catch (Exception ex) when (IsUniqueViolation(ex) || IsDeadlock(ex))
            {
                _context.ChangeTracker.Clear();
                throw new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar.", ex);
            }
            catch
            {
                // Nothing was saved; forget the half-done changes, so the context can be used again.
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<T> InSerializableTransactionAsync<T>(Func<Task<T>> work)
        {
            // Serializable keeps the rows that the busy-time check read locked until the end,
            // so another request cannot book an overlapping time in between. Without a commit, everything is rolled back.
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var result = await work();
                await transaction.CommitAsync();
                return result;
            }
            catch (Exception ex) when (IsDeadlock(ex))
            {
                _context.ChangeTracker.Clear();
                throw new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar.", ex);
            }
        }

        private static bool IsUniqueViolation(Exception ex) =>
            ex is DbUpdateException { InnerException: SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } };

        /// <summary>True when SQL Server stopped this transaction as deadlock victim; EF may wrap that error in other exceptions.</summary>
        private static bool IsDeadlock(Exception? ex)
        {
            for (; ex != null; ex = ex.InnerException)
            {
                if (ex is SqlException { Number: Deadlock })
                    return true;
            }
            return false;
        }
    }
}
