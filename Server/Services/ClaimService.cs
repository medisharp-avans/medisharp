using Server.Models.Claims_and_invoices;
using Server.Models.DTO;
using Server.Models.DTO.Common;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Models.Enums.Claims_and_invoices;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;
using Server.Utils;

namespace Server.Services
{
    public class ClaimService(IClaimRepository repository, IEncryptionService encryptionService) : IClaimService
    {
        private const string PatientPolicyNumberPurpose = "PatientPolicyNumbers";
        private const string ClaimPolicyNumberPurpose = "ClaimPolicyNumbers";

        /// <inheritdoc />
        public async Task<PagedResult<ClaimOverviewDTO>> GetOverviewPageAsync(PagedQuery query, ClaimStatus? status = null)
        {
            var (items, totalCount) = await repository.GetOverviewPageAsync(query, status);

            items = items.Select(item => item with
            {
                PolicyNumber = string.IsNullOrWhiteSpace(item.PolicyNumber)
            ? item.PolicyNumber
            : encryptionService.Decrypt(item.PolicyNumber, ClaimPolicyNumberPurpose)
            }).ToList();

            return new PagedResult<ClaimOverviewDTO>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        /// <inheritdoc />
        public async Task<ClaimDetailsDTO?> GetDetailsAsync(int claimId)
        {
            var claim = await repository.GetDetailsAsync(claimId);

            if (claim is null)
                return null;

            return claim with
            {
                CreatedAt = ConvertDateTimeTo.DutchTime(claim.CreatedAt),
                LastModifiedAt = ConvertDateTimeTo.DutchTime(claim.LastModifiedAt),
                SubmittedAt = claim.SubmittedAt.HasValue
                    ? (claim.SubmittedAt.Value)
                    : null,
                PolicyNumber = string.IsNullOrWhiteSpace(claim.PolicyNumber)
                    ? claim.PolicyNumber
                    : encryptionService.Decrypt(
                        claim.PolicyNumber,
                        ClaimPolicyNumberPurpose)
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

        /// <inheritdoc />
        public async Task UpdateClaimStatus(int claimId, int userId, UpdateClaimStatusRequestDTO status)
        {
            if (!Enum.IsDefined(status.Status))
                throw new ArgumentException("Ongeldige claimstatus.");

            if (status.Status != ClaimStatus.ToReview &&
                status.Status != ClaimStatus.ReadyToSend)
            {
                throw new ArgumentException("Deze claimstatus mag niet handmatig worden ingesteld.");
            }

            var employeeId = await repository.GetHospitalEmployeeIdByUserIdAsync(userId);

            if (employeeId is null)
                throw new UnauthorizedAccessException("De ingelogde gebruiker is geen ziekenhuismedewerker.");


            await repository.UpdateStatus(claimId, employeeId!.Value, status.Status);
        }

        /// <summary>
        /// Checks that the appointment may be claimed and returns the decrypted policy number and the amount to submit.
        /// The database has the final say on double claims (unique index), so that is not checked here.
        /// </summary>
        private (string PolicyNumber, decimal Amount) GetClaimableDetails(ClaimableAppointment appointment)
        {
            if (appointment.Status != AppointmentStatus.Voltooid)
                throw new InvalidOperationException("Afspraak is nog niet voltooid.");

            if (!appointment.HasInsurance)
                throw new InvalidOperationException("De patiënt heeft geen verzekering.");

            if (string.IsNullOrWhiteSpace(appointment.EncryptedPolicyNumber))
                throw new InvalidOperationException("De patiënt heeft geen polisnummer.");

            if (appointment.Amount is not { } amount)
                throw new InvalidOperationException("De afspraak heeft geen verwijzing met een behandeling en/of daarbijhorend behandelingsbedrag.");

            if (amount <= 0)
                throw new ArgumentException("De bijbehorende behandeling heeft geen positieve prijs.");

            var policyNumber = encryptionService.Decrypt(
                appointment.EncryptedPolicyNumber,
                PatientPolicyNumberPurpose);

            return (policyNumber, amount);
        }

        /// <inheritdoc />
        public async Task UpdateClaimLineAmount(int claimLineId, int userId, decimal amount)
        {
            var employeeId = await repository.GetHospitalEmployeeIdByUserIdAsync(userId);

            if (employeeId is null)
                throw new UnauthorizedAccessException("De ingelogde gebruiker is geen ziekenhuismedewerker.");

            if (amount <= 0)
                throw new ArgumentException(message: "Het getal moet groter zijn dan 0");

            await repository.UpdateAmount(claimLineId, employeeId!.Value, amount);
        }
    }
}