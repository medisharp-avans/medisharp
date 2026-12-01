using Referral = Server.Models.Intake.Referral;
using Server.Data;
using Server.Repositories.InterFaces;
using Server.Models.Enums;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Microsoft.EntityFrameworkCore;

namespace Server.Repositories
{
    /// <summary>Reads and persists referrals and intake patients through a scoped EF Core context.</summary>
    public class ReferralIntakeRepository(ReferralDbContext context) : IReferralIntakeRepository
    {
        /// <inheritdoc />
        public async Task<IReadOnlyList<ReferralPatientResponse>> FindPatientsByLastNameAsync(
            string lastName, int offset, CancellationToken cancellationToken) =>
            await context.Patients.AsNoTracking()
                .Where(patient => patient.LastName != null && patient.FirstName != null &&
                    patient.LastName.StartsWith(lastName))
                .OrderBy(patient => patient.LastName)
                .ThenBy(patient => patient.FirstName)
                .ThenBy(patient => patient.Id)
                .Skip(offset)
                .Take(PatientLookupRequest.PageSize)
                .Select(patient => new ReferralPatientResponse(patient.Bsn, patient.FirstName!,
                    patient.NamePrefix, patient.LastName!, patient.PostalCode, patient.HouseNumber,
                    patient.PhoneNumber, patient.Email))
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        public async Task<IReadOnlyList<OpenReferralResponse>> GetOpenPageAsync(int page, CancellationToken cancellationToken)
        {
            return await context.Referrals.AsNoTracking()
                .Where(referral => referral.Status == ReferralStatus.Open)
                .OrderBy(referral => referral.CreatedAtUtc)
                .ThenBy(referral => referral.Id)
                .Skip((page - 1) * OpenReferralsRequest.PageSize)
                .Take(OpenReferralsRequest.PageSize)
                .Select(referral => new OpenReferralResponse(referral.Specialty, referral.TreatmentCode,
                    referral.PatientName, referral.Bsn))
                .ToListAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task AddAsync(Referral referral, CancellationToken cancellationToken)
        {
            var existingPatient = await FindPatientAsync(referral.Bsn, cancellationToken);
            if (existingPatient is not null)
            {
                CompleteLegacyName(existingPatient, referral);
                referral.PatientId = existingPatient.Id;
                context.Referrals.Add(referral);
                await context.SaveChangesAsync(cancellationToken);
                return;
            }

            var newPatient = new Models.Intake.Patient
            {
                Bsn = referral.Bsn,
                FullName = referral.PatientName,
                FirstName = referral.PatientFirstName,
                NamePrefix = referral.PatientNamePrefix,
                LastName = referral.PatientLastName,
                PostalCode = referral.PatientPostalCode!,
                HouseNumber = referral.PatientHouseNumber!,
                PhoneNumber = referral.PatientPhoneNumber,
                Email = referral.PatientEmailAddress
            };
            referral.Patient = newPatient;
            context.Referrals.Add(referral);
            try
            {
                // EF saves the patient and referral in one transaction.
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when
                (exception.Entries.Any(entry => ReferenceEquals(entry.Entity, newPatient)))
            {
                // Another request may have inserted this BSN while this request was saving.
                // Retry only if that patient exists. Otherwise propagate the original failure.
                var concurrentlyCreatedPatient = await FindPatientAsync(referral.Bsn, cancellationToken);
                if (concurrentlyCreatedPatient is null) throw;

                CompleteLegacyName(concurrentlyCreatedPatient, referral);
                context.Entry(referral).Reference(entity => entity.Patient).CurrentValue = concurrentlyCreatedPatient;
                context.Entry(newPatient).State = EntityState.Detached;
                await context.SaveChangesAsync(cancellationToken);
            }
        }

        private Task<Models.Intake.Patient?> FindPatientAsync(string bsn, CancellationToken cancellationToken) =>
            context.Patients.SingleOrDefaultAsync(patient => patient.Bsn == bsn, cancellationToken);

        private static void CompleteLegacyName(Models.Intake.Patient patient, Referral referral)
        {
            if (patient.LastName is not null || referral.PatientLastName is null) return;

            patient.FirstName = referral.PatientFirstName;
            patient.NamePrefix = referral.PatientNamePrefix;
            patient.LastName = referral.PatientLastName;
        }
    }
}
