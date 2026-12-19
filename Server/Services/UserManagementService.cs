using Microsoft.AspNetCore.Identity;
using Server.Exceptions;
using Server.Models;
using Server.Models.Claims;
using Server.Models.DTO.Common;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    /// <inheritdoc />
    public class UserManagementService(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher<User> passwordHasher,
        IAuditService audit,
        ICurrentUserService currentUser,
        TimeProvider clock) : IUserManagementService
    {
        public const string NotFoundMessage = "Deze gebruiker bestaat niet.";

        public const string PatientRoleMessage =
            "Patiëntaccounts worden niet hier aangemaakt of omgezet, omdat er een patiëntdossier (met BSN) bij hoort. " +
            "Kies een rol voor een medewerker.";

        public const string OwnRoleMessage = "U kunt uw eigen rol niet wijzigen. Laat dit doen door een andere systeembeheerder.";

        public const string OwnAccountMessage =
            "U kunt uw eigen account niet deactiveren. Laat dit doen door een andere systeembeheerder.";

        /// <inheritdoc />
        public async Task<PagedResult<UserAccountDTO>> GetPageAsync(UserQueryDTO query)
        {
            // Names and email addresses of patients are personal data, so viewing the list is logged (PRI-02).
            await audit.LogViewAsync(nameof(User), details: DescribeFilters(query));

            var (items, totalCount) = await users.GetOverviewPageAsync(query);
            foreach (var item in items)
            {
                item.DeactivatedAt = AsUtc(item.DeactivatedAt);
                item.LastLoginAt = AsUtc(item.LastLoginAt);
            }

            return new PagedResult<UserAccountDTO>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount,
            };
        }

        /// <inheritdoc />
        public async Task<UserAccountDTO> GetAsync(int userId)
        {
            var user = await FindAsync(userId);
            await audit.LogViewAsync(nameof(User), user.Id.ToString(), user.PatientDetails?.Id);
            return ToDto(user);
        }

        /// <inheritdoc />
        public async Task<CreatedUserDTO> CreateAsync(CreateUserRequestDTO request)
        {
            var role = RequireStaffRole(request.Role);
            var email = request.Email.Trim();
            if (await users.EmailInUseAsync(email))
                throw new DuplicateEmailException();

            var user = new User
            {
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = email,
                Role = role,
                IsActive = true,
            };
            EnsureRoleDetails(user, role, request.Specialism);

            // Only the hash is stored; the administrator sees the password once and gives it to the employee.
            var password = TemporaryPassword.Generate();
            user.PasswordHash = passwordHasher.HashPassword(user, password);

            await users.AddAsync(user);
            await users.SaveChangesAsync();

            return new CreatedUserDTO { User = ToDto(user), TemporaryPassword = password };
        }

        /// <inheritdoc />
        public async Task<UserAccountDTO> UpdateAsync(int userId, UpdateUserRequestDTO request)
        {
            var user = await FindAsync(userId);
            var role = request.Role ?? throw new ArgumentException(UserFormDTO.RoleRequiredMessage, nameof(request));

            if (role != user.Role)
            {
                // A patient account belongs to a patient record; a staff account cannot become one, or the other way round.
                if (role == UserRole.Patient || user.Role == UserRole.Patient)
                    throw new ArgumentException(PatientRoleMessage, nameof(request));
                // Keeps at least one administrator: the one who is logged in cannot take away their own rights.
                if (IsCurrentUser(user.Id))
                    throw new InvalidOperationException(OwnRoleMessage);
            }

            var email = request.Email.Trim();
            if (!string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase) && await users.EmailInUseAsync(email, user.Id))
                throw new DuplicateEmailException();

            user.FirstName = request.FirstName.Trim();
            user.LastName = request.LastName.Trim();
            user.Email = email;
            user.Role = role;
            EnsureRoleDetails(user, role, request.Specialism);

            await users.SaveChangesAsync();
            return ToDto(user);
        }

        /// <inheritdoc />
        public async Task<UserAccountDTO> DeactivateAsync(int userId)
        {
            var user = await FindAsync(userId);
            if (IsCurrentUser(user.Id))
                throw new InvalidOperationException(OwnAccountMessage);
            if (!user.IsActive)
                return ToDto(user);

            var now = clock.GetUtcNow().UtcDateTime;
            user.IsActive = false;
            user.DeactivatedAt = now;
            // A reset link that was already sent must not work either.
            user.PasswordResetTokenHash = null;
            user.PasswordResetTokenExpiresAt = null;
            await users.SaveChangesAsync();

            // End the open sessions: no refresh any more. The JWT itself is refused by AccountLockMiddleware.
            await refreshTokens.RevokeAllByUserAsync(user.Id, now);
            return ToDto(user);
        }

        /// <inheritdoc />
        public async Task<UserAccountDTO> ActivateAsync(int userId)
        {
            var user = await FindAsync(userId);
            if (user.IsActive)
                return ToDto(user);

            user.IsActive = true;
            user.DeactivatedAt = null;
            await users.SaveChangesAsync();
            return ToDto(user);
        }

        private async Task<User> FindAsync(int userId) =>
            await users.GetWithRoleDetailsAsync(userId) ?? throw new KeyNotFoundException(NotFoundMessage);

        private bool IsCurrentUser(int userId) => currentUser.Get()?.UserId == userId;

        /// <summary>The role of a new account; a missing role or Patient is refused (AC-BEH-02_2).</summary>
        private static UserRole RequireStaffRole(UserRole? role) => role switch
        {
            null => throw new ArgumentException(UserFormDTO.RoleRequiredMessage, nameof(role)),
            UserRole.Patient => throw new ArgumentException(PatientRoleMessage, nameof(role)),
            { } staffRole => staffRole,
        };

        /// <summary>
        /// Adds the record that the role needs elsewhere in the app, when the user does not have it yet: a specialist
        /// (with specialism) for planning, a GP for referrals, an administration employee for claims.
        /// A record of an earlier role is kept, because appointments, referrals and claims still refer to it.
        /// </summary>
        private static void EnsureRoleDetails(User user, UserRole role, Specialism? specialism)
        {
            switch (role)
            {
                case UserRole.Specialist:
                    var chosen = specialism ?? throw new ArgumentException("Kies het specialisme van de specialist.", nameof(specialism));
                    if (user.SpecialistDetails is null)
                        user.SpecialistDetails = new Specialist { User = user, Specialism = chosen };
                    else
                        user.SpecialistDetails.Specialism = chosen;
                    break;
                case UserRole.Huisarts:
                    user.GeneralPractitionerDetails ??= new GeneralPractitioner { User = user };
                    break;
                case UserRole.Administratiemedewerker:
                    user.AdministrationEmployeeDetails ??= new AdministrationEmployee { User = user };
                    break;
            }
        }

        private static UserAccountDTO ToDto(User user) => new()
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Role = user.Role,
            Specialism = user.Role == UserRole.Specialist ? user.SpecialistDetails?.Specialism : null,
            IsActive = user.IsActive,
            // SQL Server does not store the time zone; marked as UTC the JSON ends with 'Z', so the browser shows local time.
            DeactivatedAt = AsUtc(user.DeactivatedAt),
            IsLockedOut = user.IsLockedOut,
            LastLoginAt = AsUtc(user.LastLoginAt),
        };

        private static DateTime? AsUtc(DateTime? moment) =>
            moment is { } value ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : null;

        /// <summary>The filters used, for example <c>Gebruikersoverzicht: rol Specialist, gedeactiveerd</c>, without the search text.</summary>
        private static string DescribeFilters(UserQueryDTO query)
        {
            var filters = new List<string>();
            // The search text can be a patient's name, so only that there was a search is logged.
            if (!string.IsNullOrWhiteSpace(query.Search)) filters.Add("met zoekterm");
            if (query.Role is not null) filters.Add($"rol {query.Role}");
            if (query.IsActive is not null) filters.Add(query.IsActive.Value ? "actief" : "gedeactiveerd");

            var description = filters.Count == 0 ? "Gebruikersoverzicht" : "Gebruikersoverzicht: " + string.Join(", ", filters);
            return $"{description} (pagina {query.Page})";
        }
    }
}
