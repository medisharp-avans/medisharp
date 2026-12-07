using Server.Models.Claims_and_invoices;
using Server.Models.DTO;
using Server.Models.DTO.Common;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Models.Enums.Claims_and_invoices;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class ClaimService(IClaimRepository _repository) : IClaimService
    {
        /// <inheritdoc />
        public async Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var (items, totalCount) = await _repository.GetOverviewPageAsync(query, status);

            return new PagedResult<ClaimOverviewDTO>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        /// <inheritdoc />
        public Task<int> CountToReviewAsync() => _repository.CountToReviewAsync();

        /// <inheritdoc />
        public async Task<Claim> AddClaimLineAsync(int appointmentId)
        {
            var appointment = await _repository.GetClaimableAppointmentAsync(appointmentId)
                ?? throw new KeyNotFoundException($"Appointment {appointmentId} does not exist.");

            var (policyNumber, amount) = GetClaimableDetails(appointment);

            return await _repository.AddLineToOpenClaimAsync(
                appointment.PatientId, policyNumber, appointment.Id, amount);
        }

        /// <summary>
        /// Checks that the appointment may be claimed and returns the policy number and the amount to submit.
        /// The database has the final say on double claims (unique index), so that is not checked here.
        /// </summary>
        private static (string PolicyNumber, decimal Amount) GetClaimableDetails(ClaimableAppointment appointment)
        {
            if (appointment.Status != AppointmentStatus.Voltooid)
                throw new InvalidOperationException($"Appointment {appointment.Id} is not fulfilled.");

            if (!appointment.HasInsurance)
                throw new InvalidOperationException($"The patient of appointment {appointment.Id} has no insurance, so there is nothing to claim.");

            if (string.IsNullOrWhiteSpace(appointment.PolicyNumber))
                throw new InvalidOperationException($"The patient of appointment {appointment.Id} has no policy number.");

            if (appointment.Amount is not { } amount)
                throw new InvalidOperationException($"Appointment {appointment.Id} has no referral with a treatment, so there is no amount to claim.");

            if (amount <= 0)
                throw new InvalidOperationException($"The treatment of appointment {appointment.Id} has no positive cost.");

            return (appointment.PolicyNumber, amount);
        }
    }
}