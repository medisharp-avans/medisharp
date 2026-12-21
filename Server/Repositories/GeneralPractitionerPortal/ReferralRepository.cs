using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Data;
using Server.Repositories.InterFaces;

namespace Server.Repositories.GeneralPractitionerPortal
{
    public class ReferralRepository : Repository<Referral>, IReferralRepository
    {
        public ReferralRepository(AppDbContext context)
            : base(context)
        {
        }

        /// <summary>Resolves the authenticated user to the GP who owns a referral.</summary>
        public Task<int?> FindGeneralPractitionerIdAsync(int userId, CancellationToken cancellationToken) =>
            _context.GeneralPractitioners.Where(gp => gp.UserId == userId)
                .Select(gp => (int?)gp.Id).SingleOrDefaultAsync(cancellationToken);

        /// <summary>Returns up to five patients assigned to the GP, sorted by surname and first name.</summary>
        public async Task<ReferralPatientSearchDTO> FindPatientsByNameAsync(
            string name, int gpUserId, CancellationToken cancellationToken)
        {
            const int limit = 5;
            var matches = await _context.Patients.AsNoTracking()
                .Where(patient => patient.GeneralPractitioner != null &&
                    patient.GeneralPractitioner.UserId == gpUserId)
                .Select(patient => new
                {
                    patient.Id, patient.Bsn,
                    NamePrefix = patient.LastName != null || patient.User == null ? patient.NamePrefix : patient.User.NamePrefix,
                    patient.PostalCode, patient.HouseNumber, patient.PhoneNumber,
                    FirstName = patient.FirstName ?? (patient.User == null ? null : patient.User.FirstName),
                    LastName = patient.LastName ?? (patient.User == null ? null : patient.User.LastName),
                    Email = patient.User != null ? patient.User.Email : patient.Email ?? ""
                })
                .Where(patient => patient.LastName != null && patient.FirstName != null &&
                    (patient.LastName.StartsWith(name) ||
                     (patient.NamePrefix + " " + patient.LastName).StartsWith(name) ||
                     (patient.FirstName + " " + patient.LastName).StartsWith(name) ||
                     (patient.FirstName + " " + patient.NamePrefix + " " + patient.LastName).StartsWith(name)))
                .OrderBy(patient => patient.LastName).ThenBy(patient => patient.FirstName).ThenBy(patient => patient.Id)
                .Take(limit + 1)
                .Select(patient => new ReferralPatientDTO(patient.Bsn, patient.FirstName!, patient.NamePrefix,
                    patient.LastName!, patient.PostalCode ?? "", patient.HouseNumber ?? "", patient.PhoneNumber, patient.Email))
                .ToListAsync(cancellationToken);

            return new ReferralPatientSearchDTO(matches.Take(limit).ToArray(), matches.Count > limit);
        }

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
                        : (referral.Patient.User == null ? "" : referral.Patient.User.FirstName + " " + (referral.Patient.User.NamePrefix == null ? "" : referral.Patient.User.NamePrefix + " ") + referral.Patient.User.LastName),
                    referral.Specialism, referral.Urgency.ToString(), referral.Status, referral.TreatmentCode,
                    referral.Patient.Bsn, !ownerUserId.HasValue &&
                        referral.SchedulingIssue == ReferralSchedulingIssue.ExternalCalendarUnavailable
                            ? nameof(ReferralSchedulingIssue.ExternalCalendarUnavailable)
                            : null))
                .ToListAsync(cancellationToken);
        }

        /// <summary>Loads the two selectable lists from the reference data table.</summary>
        public async Task<ReferralOptionsDTO> GetOptionsAsync(CancellationToken cancellationToken)
        {
            var medication = await _context.Medications.AsNoTracking().Where(m => m.IsActive)
                .Select(m => m.Name).Distinct().OrderBy(name => name).ToListAsync(cancellationToken);
            var allergies = Enum.GetNames<Allergen>().Order().ToList();
            return new ReferralOptionsDTO(medication, allergies);
        }

        /// <summary>Reuses a matching BSN and commits any new patient and referral together.</summary>
        public async Task AddIntakeAsync(Patient submittedPatient, Referral referral, CancellationToken cancellationToken)
        {
            if (submittedPatient is { UserId: null, User: null, IsTemporaryPatient: false })
                throw new ArgumentException("A patient without a user account must be temporary.",
                    nameof(submittedPatient));

            var existing = await FindPatientAsync(submittedPatient.Bsn, cancellationToken);
            referral.Patient = existing ?? submittedPatient;
            if (existing is not null)
            {
                CompletePatient(existing, submittedPatient);
                MoveAllergies(submittedPatient, existing);
            }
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
                MoveAllergies(submittedPatient, registered);
                _context.Entry(referral).Reference(entity => entity.Patient).CurrentValue = registered;
                _context.Entry(submittedPatient).State = EntityState.Detached;
                await SaveIntakeAsync(cancellationToken);
            }
        }

        /// <inheritdoc />
        public Task<bool> IsEmailOfOtherPatientAsync(string email, string bsn, CancellationToken cancellationToken) =>
            _context.Patients.AnyAsync(patient => patient.Email == email && patient.Bsn != bsn, cancellationToken);

        // An allergy the patient already has is not added a second time.
        private void MoveAllergies(Patient from, Patient to)
        {
            foreach (var allergy in from.Allergies.ToList())
            {
                from.Allergies.Remove(allergy);
                if (to.Allergies.Any(known => known.Description == allergy.Description))
                    _context.Entry(allergy).State = EntityState.Detached;
                else
                    to.Allergies.Add(allergy);
            }
        }

        private Task<Patient?> FindPatientAsync(string bsn, CancellationToken cancellationToken) =>
            _context.Patients.Include(patient => patient.User).Include(patient => patient.Allergies)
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
            if (!MatchesIfKnown(stored.FirstName ?? stored.User?.FirstName, submitted.FirstName) ||
                !MatchesIfKnown(lastName, submittedLastName) ||
                (stored.LastName is not null && !SameText(stored.NamePrefix, submitted.NamePrefix)) ||
                !MatchesIfKnown(WithoutSpaces(stored.PostalCode), WithoutSpaces(submitted.PostalCode)) ||
                !MatchesIfKnown(WithoutSpaces(stored.HouseNumber), WithoutSpaces(submitted.HouseNumber)) ||
                !MatchesIfKnown(stored.User?.Email ?? stored.Email, submitted.Email) ||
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
            if (stored.User is null) stored.Email ??= submitted.Email;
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
