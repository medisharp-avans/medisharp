using Microsoft.Data.SqlClient;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Repositories.InterFaces;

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
        public async Task RecordExternalCalendarUnavailableAsync(int referralId, CancellationToken cancellationToken)
        {
            await _context.Referrals.Where(r => r.Id == referralId && r.Status == "Open")
                .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.SchedulingIssue,
                    ReferralSchedulingIssue.ExternalCalendarUnavailable), cancellationToken);
        }

        /// <inheritdoc />
        public async Task<OverdueReferralAppointmentsPageDTO> GetOverdueReferralAppointmentsAsync(int page,
            CancellationToken cancellationToken)
        {
            const int pageSize = 25;
            // Referral timestamps are UTC, while appointment times and the target are Dutch wall-clock times.
            var items = await _context.Appointments.AsNoTracking()
                .Where(a => a.IsAutoScheduled && a.Status == AppointmentStatus.Ingepland && a.ReferralId != null)
                .Select(a => new
                {
                    Appointment = a,
                    ReceivedAt = EF.Functions.AtTimeZone(EF.Functions.AtTimeZone(a.Referral!.CreatedAt, "UTC"),
                        "W. Europe Standard Time")
                })
                .Where(row => row.Appointment.StartTime.Date > row.ReceivedAt.Date.AddDays(Referral.SchedulingTargetDays) ||
                    (row.Appointment.StartTime.Date == row.ReceivedAt.Date.AddDays(Referral.SchedulingTargetDays) &&
                        row.Appointment.StartTime.TimeOfDay > row.ReceivedAt.TimeOfDay))
                .OrderBy(row => row.Appointment.StartTime).ThenBy(row => row.Appointment.Id)
                .Skip((page - 1) * pageSize).Take(pageSize + 1)
                .Select(row => new OverdueReferralAppointmentDTO(
                    row.Appointment.ReferralId!.Value,
                    row.Appointment.Patient.FirstName != null && row.Appointment.Patient.LastName != null
                        ? row.Appointment.Patient.FirstName + " " +
                            (row.Appointment.Patient.NamePrefix == null ? "" : row.Appointment.Patient.NamePrefix + " ") +
                            row.Appointment.Patient.LastName
                        : (row.Appointment.Patient.User == null ? "" :
                            row.Appointment.Patient.User.FirstName + " " + (row.Appointment.Patient.User.NamePrefix == null ? "" : row.Appointment.Patient.User.NamePrefix + " ") + row.Appointment.Patient.User.LastName),
                    row.Appointment.Referral!.Specialism, row.Appointment.StartTime))
                .ToListAsync(cancellationToken);

            var hasNextPage = items.Count > pageSize;
            if (hasNextPage) items.RemoveAt(pageSize);
            return new OverdueReferralAppointmentsPageDTO(items, hasNextPage);
        }

        /// <inheritdoc />
        public async Task<Appointment> CreateAsync(CreateAppointmentDTO dto)
        {
            var appointment = new Appointment
            {
                PatientId = dto.PatientId,
                StartTime = dto.StartTime,
                EndTime = dto.EndTime,
                SpecialistId = dto.SpecialistId,
                Status = AppointmentStatus.Ingepland,
                ReferralId = dto.ReferralId,
                TreatmentCode = await _context.Referrals.Where(r => r.Id == dto.ReferralId)
                    .Select(r => r.TreatmentCode).SingleAsync(),
                IsAutoScheduled = dto.IsAutoScheduled
            };

            _context.Add(appointment);
            await _context.SaveChangesAsync();
            return appointment;
        }

        /// <inheritdoc />
        public async Task<Appointment> CreateWithReferralAsync(
            CreateAppointmentDTO appointmentDto,
            CreateReferralRequestDTO referralDto)
        {
            var referral = new Referral
            {
                PatientId = referralDto.PatientId,
                GeneralPractitionerId = referralDto.GeneralPractitionerId,
                Specialism = referralDto.Specialism,
                PreferredSpecialistId = referralDto.PreferredSpecialistId,
                Reason = referralDto.Reason,
                ClinicalQuestion = referralDto.Questionnaire,
                Urgency = referralDto.Urgency,
                TreatmentCode = referralDto.TreatmentCode,
                Status = "Ingepland",
                CreatedAt = DateTime.UtcNow
            };

            var appointment = new Appointment
            {
                PatientId = appointmentDto.PatientId,
                SpecialistId = appointmentDto.SpecialistId,
                StartTime = appointmentDto.StartTime,
                EndTime = appointmentDto.EndTime,
                Status = AppointmentStatus.Ingepland,
                Referral = referral,
                TreatmentCode = referral.TreatmentCode,
                IsAutoScheduled = appointmentDto.IsAutoScheduled
            };

            _context.Appointments.Add(appointment);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                throw new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar.", ex);
            }

            return appointment;
        }

        /// <inheritdoc />
        public async Task<Appointment> CreateForReferralAsync(Referral referral, SpecialistAppointmentDTO slot,
            CancellationToken cancellationToken = default)
        {
            var previousStatus = referral.Status;
            var previousIssue = referral.SchedulingIssue;
            var appointment = new Appointment
            {
                PatientId = referral.PatientId,
                SpecialistId = slot.SpecialistId,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Status = AppointmentStatus.Ingepland,
                Referral = referral,
                TreatmentCode = referral.TreatmentCode,
                IsAutoScheduled = true
            };
            referral.Status = "Ingepland";
            referral.SchedulingIssue = null;
            _context.Entry(referral).Property(r => r.SchedulingIssue).IsModified = true;
            _context.Appointments.Add(appointment);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (IsUniqueViolation(ex) || IsDeadlock(ex))
            {
                // Undo the pending changes so the referral stays open and a retry starts clean.
                _context.Entry(appointment).State = EntityState.Detached;
                referral.Status = previousStatus;
                referral.SchedulingIssue = previousIssue;
                _context.Entry(referral).State = EntityState.Unchanged;
                throw new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar.", ex);
            }

            return appointment;
        }

        /// <inheritdoc />
        public Task<Appointment?> GetForChangeAsync(int id) =>
            _context.Appointments
                .Include(a => a.Referral)
                    .ThenInclude(r => r!.TreatmentCodeDetails)
                .FirstOrDefaultAsync(a => a.Id == id);

        /// <inheritdoc />
        public Task<int?> GetPatientIdByUserIdAsync(int userId) =>
            _context.Patients
                .Where(p => p.UserId == userId)
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync();

        /// <inheritdoc />
        public Task<List<AppointmentOverviewItemDTO>> GetOverviewAsync(int? patientId, int? specialistId, DateTime from, DateTime to)
        {
            var query = _context.Appointments.AsNoTracking()
                .Where(a => a.StartTime >= from && a.StartTime < to);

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
                    PatientName = a.Patient.FirstName != null && a.Patient.LastName != null
                        ? a.Patient.FirstName + " " +
                            (a.Patient.NamePrefix == null ? "" : a.Patient.NamePrefix + " ") + a.Patient.LastName
                        : (a.Patient.User == null ? "" : a.Patient.User.FirstName + " " + (a.Patient.User.NamePrefix == null ? "" : a.Patient.User.NamePrefix + " ") + a.Patient.User.LastName),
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
