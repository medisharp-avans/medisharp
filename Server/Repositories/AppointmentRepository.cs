using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class AppointmentRepository(AppDbContext context) : Repository<Appointment>(context), IAppointmentRepository
    {
        // SQL Server: 2601 = unique index geschonden, 2627 = unique constraint geschonden
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int AgendaLockTimeoutMs = 10_000;
        private const string SlotTakenMessage = "Dit tijdslot is niet meer beschikbaar.";

        /// <inheritdoc />
        public Task<Appointment> CreateAsync(CreateAppointmentDTO dto)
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

            return SaveWithoutOverlapAsync(appointment, CancellationToken.None);
        }

        /// <inheritdoc />
        public Task<Appointment> CreateWithReferralAsync(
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

            return SaveWithoutOverlapAsync(appointment, CancellationToken.None);
        }

        /// <inheritdoc />
        public Task<Appointment> CreateForReferralAsync(Referral referral, SpecialistAppointmentDTO slot,
            CancellationToken cancellationToken = default)
        {
            var appointment = new Appointment
            {
                PatientId = referral.PatientId,
                SpecialistId = slot.SpecialistId,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Status = AppointmentStatus.Ingepland,
                Referral = referral
            };
            referral.Status = "Ingepland";

            return SaveWithoutOverlapAsync(appointment, cancellationToken);
        }

        /// <summary>
        /// Saves a new appointment only when it does not overlap another active appointment of the same specialist.
        /// Every booking route (manual, automatic and from a referral) goes through here.
        /// </summary>
        /// <remarks>
        /// The planner checks availability before this call, but two requests can both see the same free time.
        /// A unique index only catches equal start times (09:00-10:00 and 09:30-10:30 would both pass), so the
        /// specialist's agenda is locked for the length of the transaction and the overlap is checked again inside it.
        /// </remarks>
        /// <exception cref="SlotUnavailableException">Thrown when the time overlaps an existing appointment.</exception>
        private async Task<Appointment> SaveWithoutOverlapAsync(Appointment appointment,
            CancellationToken cancellationToken)
        {
            _context.Appointments.Add(appointment);
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                await LockSpecialistAgendaAsync(appointment.SpecialistId, cancellationToken);

                var overlaps = await _context.Appointments.AnyAsync(other =>
                    other.SpecialistId == appointment.SpecialistId &&
                    other.Status != AppointmentStatus.Geannuleerd &&
                    other.StartTime < appointment.EndTime &&
                    other.EndTime > appointment.StartTime, cancellationToken);
                if (overlaps) throw new SlotUnavailableException(SlotTakenMessage);

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return appointment;
            }
            catch (Exception exception)
            {
                // Nothing was stored: undo the pending changes so the referral keeps its old status
                // and a retry with the same context starts clean.
                DiscardPendingChanges();
                if (exception is DbUpdateException update && IsUniqueViolation(update))
                    throw new SlotUnavailableException(SlotTakenMessage, update);
                throw;
            }
        }

        /// <summary>
        /// Takes an exclusive SQL Server application lock on one specialist's agenda until the transaction ends,
        /// so bookings for the same specialist are checked and saved one at a time.
        /// </summary>
        private Task LockSpecialistAgendaAsync(int specialistId, CancellationToken cancellationToken)
        {
            var resource = $"appointments:specialist:{specialistId}";
            return _context.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = {AgendaLockTimeoutMs};
                IF @result < 0 THROW 51000, 'Could not lock the specialist agenda.', 1;
                """, cancellationToken);
        }

        private void DiscardPendingChanges()
        {
            foreach (var entry in _context.ChangeTracker.Entries()
                         .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                         .ToList())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.State = EntityState.Detached;
                    continue;
                }

                entry.CurrentValues.SetValues(entry.OriginalValues);
                entry.State = EntityState.Unchanged;
            }
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
    }
}