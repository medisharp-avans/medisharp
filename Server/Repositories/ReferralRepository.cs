using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models.DTO.Responses;
using Server.Data;
using Server.Models.DTO.Requests;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class ReferralRepository : Repository<Referral>, IReferralRepository
    {
        public ReferralRepository(AppDbContext context)
            : base(context)
        {
        }

        public async Task<Referral> CreateAsync(CreateReferralRequestDTO dto)
        {
            var referral = new Referral
            {
                PatientId = dto.PatientId,
                GeneralPractitionerId = dto.GeneralPractitionerId,
                Specialism = dto.Specialism,
                PreferredSpecialistId = dto.PreferredSpecialistId,
                Reason = dto.Reason,
                Questionnaire = dto.Questionnaire ?? string.Empty,
                Urgency = dto.Urgency,
                TreatmentCode = dto.TreatmentCode,
                Status = "Open",
                CreatedAt = DateTime.UtcNow
            };

            _context.Referrals.Add(referral);
            await _context.SaveChangesAsync();

            return referral;
        }

        /// <summary>Resolves the authenticated user to the GP who owns a referral.</summary>
        public Task<int?> FindGeneralPractitionerIdAsync(int userId, CancellationToken cancellationToken) =>
            _context.GeneralPractitioners.Where(gp => gp.UserId == userId)
                .Select(gp => (int?)gp.Id).SingleOrDefaultAsync(cancellationToken);

        /// <summary>Returns the minimum patient details needed to prefill the form.</summary>
        public async Task<IReadOnlyList<ReferralPatientDTO>> FindPatientsByLastNameAsync(
            string lastName, int offset, CancellationToken cancellationToken) =>
            await _context.Patients.AsNoTracking()
                .Select(patient => new
                {
                    patient.Id, patient.Bsn, patient.NamePrefix,
                    patient.PostalCode, patient.HouseNumber, patient.PhoneNumber,
                    FirstName = patient.FirstName ?? (patient.User == null ? null : patient.User.SurName),
                    LastName = patient.LastName ?? (patient.User == null ? null : patient.User.LastName),
                    Email = patient.Email ?? (patient.User == null ? "" : patient.User.Email)
                })
                .Where(patient => patient.LastName != null && patient.FirstName != null &&
                    patient.LastName.StartsWith(lastName))
                .OrderBy(patient => patient.LastName).ThenBy(patient => patient.FirstName).ThenBy(patient => patient.Id)
                .Skip(offset).Take(PatientLookupDTO.PageSize)
                .Select(patient => new ReferralPatientDTO(patient.Bsn, patient.FirstName!, patient.NamePrefix,
                    patient.LastName!, patient.PostalCode ?? "", patient.HouseNumber ?? "", patient.PhoneNumber, patient.Email))
                .ToListAsync(cancellationToken);

        /// <summary>Returns open referrals, optionally restricted to their creating GP.</summary>
        public async Task<IReadOnlyList<ReferralListItemDTO>> GetOpenPageAsync(
            int page, int? ownerUserId, CancellationToken cancellationToken)
        {
            const int pageSize = 25;
            var query = _context.Referrals.AsNoTracking().Where(referral => referral.Status == "Open");
            if (ownerUserId.HasValue)
                query = query.Where(referral => referral.GeneralPractitioner.UserId == ownerUserId);

            return await query.OrderBy(referral => referral.CreatedAt).ThenBy(referral => referral.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(referral => new ReferralListItemDTO(referral.Id,
                    referral.Patient.FirstName != null && referral.Patient.LastName != null
                        ? referral.Patient.FirstName + " " +
                            (referral.Patient.NamePrefix == null ? "" : referral.Patient.NamePrefix + " ") +
                            referral.Patient.LastName
                        : (referral.Patient.User == null ? "" : referral.Patient.User.FullName),
                    referral.Specialism, referral.Urgency, referral.Status, referral.TreatmentCode, referral.Patient.Bsn))
                .ToListAsync(cancellationToken);
        }

        /// <summary>Loads the two selectable lists from the reference data table.</summary>
        public async Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken)
        {
            var options = await _context.ReferralOptions.AsNoTracking()
                .OrderBy(option => option.Name).ToListAsync(cancellationToken);
            return new ReferralOptionsDTO(
                options.Where(option => option.Category == "Medication").Select(option => option.Name).ToList(),
                options.Where(option => option.Category == "Allergy").Select(option => option.Name).ToList());
        }

        /// <summary>Reuses a matching BSN and commits any new patient and referral together.</summary>
        public async Task AddIntakeAsync(Patient submittedPatient, Referral referral, CancellationToken cancellationToken)
        {
            var existing = await FindPatientAsync(submittedPatient.Bsn, cancellationToken);
            referral.Patient = existing ?? submittedPatient;
            if (existing is not null) CompletePatient(existing, submittedPatient);
            _context.Referrals.Add(referral);

            try
            {
                await SaveIntakeAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (existing is null &&
                exception.Entries.Any(entry => ReferenceEquals(entry.Entity, submittedPatient)))
            {
                // SQL Server may have rejected a concurrent registration of the same BSN.
                var registered = await FindPatientAsync(submittedPatient.Bsn, cancellationToken);
                if (registered is null) throw;
                CompletePatient(registered, submittedPatient);
                _context.Entry(referral).Reference(entity => entity.Patient).CurrentValue = registered;
                _context.Entry(submittedPatient).State = EntityState.Detached;
                await SaveIntakeAsync(cancellationToken);
            }
        }

        private Task<Patient?> FindPatientAsync(string bsn, CancellationToken cancellationToken) =>
            _context.Patients.Include(patient => patient.User)
                .SingleOrDefaultAsync(patient => patient.Bsn == bsn, cancellationToken);

        private async Task SaveIntakeAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception) when (exception.Entries.Any(entry => entry.Entity is Patient))
            {
                throw new PatientDetailsMismatchException();
            }
        }

        // Check the known details before filling any field missing in an older patient record.
        private static void CompletePatient(Patient stored, Patient submitted)
        {
            var lastName = stored.LastName ?? stored.User?.LastName;
            var submittedLastName = stored.LastName is null
                ? $"{submitted.NamePrefix} {submitted.LastName}".Trim()
                : submitted.LastName;
            if (!MatchesIfKnown(stored.FirstName ?? stored.User?.SurName, submitted.FirstName) ||
                !MatchesIfKnown(lastName, submittedLastName) ||
                (stored.LastName is not null && !SameText(stored.NamePrefix, submitted.NamePrefix)) ||
                !MatchesIfKnown(WithoutSpaces(stored.PostalCode), WithoutSpaces(submitted.PostalCode)) ||
                !MatchesIfKnown(WithoutSpaces(stored.HouseNumber), WithoutSpaces(submitted.HouseNumber)) ||
                !MatchesIfKnown(stored.Email ?? stored.User?.Email, submitted.Email) ||
                (submitted.PhoneNumber is not null &&
                    !MatchesIfKnown(PhoneDigits(stored.PhoneNumber), PhoneDigits(submitted.PhoneNumber))))
            {
                throw new PatientDetailsMismatchException();
            }

            stored.FirstName ??= submitted.FirstName;
            if (stored.LastName is null)
            {
                stored.NamePrefix = submitted.NamePrefix;
                stored.LastName = submitted.LastName;
            }
            stored.PostalCode ??= submitted.PostalCode;
            stored.HouseNumber ??= submitted.HouseNumber;
            stored.PhoneNumber ??= submitted.PhoneNumber;
            stored.Email ??= stored.User?.Email ?? submitted.Email;
        }

        private static bool MatchesIfKnown(string? stored, string? submitted) =>
            string.IsNullOrWhiteSpace(stored) || SameText(stored, submitted);

        private static bool SameText(string? left, string? right) =>
            string.Equals(left?.Trim() ?? "", right?.Trim() ?? "", StringComparison.OrdinalIgnoreCase);

        private static string? WithoutSpaces(string? value) => value?.Replace(" ", "");

        private static string? PhoneDigits(string? value) =>
            value?.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");

    }
}
