using Microsoft.Data.SqlClient;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Utils;

namespace Server.Repositories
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
        public async Task<Appointment> CreateAsync(CreateAppointmentDTO dto)
        {
            var appointment = new Appointment
            {
                PatientId = dto.PatientId,
                StartTime = dto.StartTime,
                EndTime = dto.EndTime,
                SpecialistId = dto.SpecialistId,
                Status = AppointmentStatus.Ingepland,
                ReferralId = dto.ReferralId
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
                Questionnaire = referralDto.Questionnaire ?? string.Empty,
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
        public async Task<Appointment?> GetByIdWithReferralAsync(int id)
        {
            return await _dbSet
                .Include(a => a.Referral)
                .FirstOrDefaultAsync(a => a.Id == id);
        }

        /// <inheritdoc />
        public async Task<Appointment> UpdateStatus(Appointment appointment, AppointmentStatus status)
        {

            appointment.Status = status;

            if(appointment.ReferralId != null)
            {
                appointment.Referral!.Status = "Gesloten";
            }

            await _context.SaveChangesAsync();

            return appointment;
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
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
                    // FirstName + LastName instead of the computed FullName, so the query only reads these two columns
                    // and not the whole user row (with the password hash).
                    PatientName = a.Patient.User!.FirstName + " " + a.Patient.User.LastName,
                    SpecialistName = a.Specialist.User.FirstName + " " + a.Specialist.User.LastName,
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

        /// <inheritdoc />
        public async Task<bool> CanUpdateAppointment(int userId, Appointment appointment)
        {
            var specialist = await GetSpecialistByUserId(userId);

            if (appointment.SpecialistId == specialist!.Id)
                return true;

            return false;
        }

        private async Task<Specialist?> GetSpecialistByUserId(int userId)
        {
            return await _context.Specialists.FirstOrDefaultAsync(sp => sp.UserId == userId);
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