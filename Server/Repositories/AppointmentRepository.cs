using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class AppointmentRepository(AppDbContext context) : Repository<Appointment>(context), IAppointmentRepository
    {
        // SQL Server: 2601 = unique index geschonden, 2627 = unique constraint geschonden
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;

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
                Referral = referral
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
                    PatientName = a.Patient.User.FullName,
                    SpecialistName = a.Specialist.User.FullName,
                    Specialism = a.Specialist.Specialism.ToString(),
                    Treatment = a.Referral != null ? a.Referral.TreatmentCodeDetails.Description : null
                })
                .ToListAsync();
        }

        /// <summary>
        /// Saves the changes to tracked appointments, for example the new status of a cancelled appointment
        /// ("Geannuleerd" or "TeLaatGeannuleerd", which DEC-04 uses for the invoice, AC-DEC-04_3).
        /// When saving fails, the half-done changes are forgotten, so the context can be used again.
        /// </summary>
        /// <exception cref="AppointmentNotChangeableException">Thrown when the appointment was changed by someone else after it was read.</exception>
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
            catch
            {
                // Nothing was saved; forget the half-done changes, so the context can be used again.
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
    }
}