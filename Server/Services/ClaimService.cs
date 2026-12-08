using Server.Models;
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
    public class ClaimService(IClaimRepository repository) : IClaimService
    {
        /// <inheritdoc />
        public async Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var (items, totalCount) = await repository.GetOverviewPageAsync(query, status);

            return new PagedResult<ClaimOverviewDTO>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        /// <inheritdoc />
        public Task<int> CountToReviewAsync() => repository.CountToReviewAsync();

        /// <inheritdoc />
        public async Task<Claim> AddClaimLineAsync(int appointmentId)
        {
            var claimingAppointment = await repository.GetClaimableAppointmentAsync(appointmentId)
                ?? throw new KeyNotFoundException("Afspraak waarvoor u een claim wilt maken bestaat niet.");

            var (policyNumber, amount) = GetClaimableDetails(claimingAppointment);

            return await repository.AddLineToOpenClaimAsync(
                claimingAppointment.PatientId, policyNumber, claimingAppointment.Id, amount);
        }

        /// <summary>
        /// Checks that the appointment may be claimed and returns the policy number and the amount to submit.
        /// The database has the final say on double claims (unique index), so that is not checked here.
        /// </summary>
        private static (string PolicyNumber, decimal Amount) GetClaimableDetails(ClaimableAppointment appointment)
        {
            if (appointment.Status != AppointmentStatus.Voltooid)
                throw new InvalidOperationException($"Afspraak is nog niet voldaan.");

            if (!appointment.HasInsurance)
                throw new InvalidOperationException($"The patiënt heeft geen verzekering.");

            if (string.IsNullOrWhiteSpace(appointment.PolicyNumber))
                throw new InvalidOperationException($"The patiënt heeft geen policy nummer.");

            if (appointment.Amount is not { } amount)
                throw new InvalidOperationException($"De afspraak heeft geen verwijzing met een behandeling en/of daarbijhorende behandelingsbedrag.");

            if (amount <= 0)
                throw new InvalidOperationException($"De bijbehorende behandeling heeft geen positieve prijs.");

            return (appointment.PolicyNumber, amount);
        }
    }
}