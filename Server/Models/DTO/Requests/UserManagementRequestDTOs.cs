using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Server.Models.DTO.Common;
using Server.Models.Enums;

namespace Server.Models.DTO.Requests
{
    /// <summary>Search, filters and page of the user overview for the system administrator.</summary>
    public class UserQueryDTO : PagedQuery
    {
        /// <summary>Only users with this role; all roles when empty.</summary>
        public UserRole? Role { get; set; }

        /// <summary><c>true</c>: only active accounts, <c>false</c>: only deactivated accounts, empty: both.</summary>
        public bool? IsActive { get; set; }
    }

    /// <summary>
    /// The fields an administrator fills in for an account (BEH-02). Shared by creating and changing an account.
    /// </summary>
    public abstract class UserFormDTO : IValidatableObject
    {
        [Required(ErrorMessage = "Vul de voornaam in.")]
        [StringLength(100, ErrorMessage = "De voornaam mag maximaal 100 tekens zijn.")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vul de achternaam in.")]
        [StringLength(100, ErrorMessage = "De achternaam mag maximaal 100 tekens zijn.")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vul het e-mailadres in.")]
        [EmailAddress(ErrorMessage = "Vul een geldig e-mailadres in.")]
        [StringLength(100, ErrorMessage = "Het e-mailadres mag maximaal 100 tekens zijn.")]
        public string Email { get; set; } = string.Empty;

        /// <summary>The role decides what the user may do. Required: an account without a role is never saved (AC-BEH-02_2).</summary>
        [Required(ErrorMessage = RoleRequiredMessage)]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public UserRole? Role { get; set; }

        /// <summary>The specialism of a specialist; required for the role Specialist and ignored for every other role.</summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Specialism? Specialism { get; set; }

        public const string RoleRequiredMessage = "Een rol is verplicht. Kies de rol van de gebruiker.";

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // [Required] does not catch a name of only spaces once it is trimmed.
            if (string.IsNullOrWhiteSpace(FirstName))
                yield return new ValidationResult("Vul de voornaam in.", [nameof(FirstName)]);
            if (string.IsNullOrWhiteSpace(LastName))
                yield return new ValidationResult("Vul de achternaam in.", [nameof(LastName)]);
            if (Role is { } role && !Enum.IsDefined(role))
                yield return new ValidationResult(RoleRequiredMessage, [nameof(Role)]);
            if (Role == UserRole.Specialist && (Specialism is not { } specialism || !Enum.IsDefined(specialism)))
                yield return new ValidationResult("Kies het specialisme van de specialist.", [nameof(Specialism)]);
        }
    }

    /// <summary>A new account for an employee (AC-BEH-02_1).</summary>
    public class CreateUserRequestDTO : UserFormDTO
    {
    }

    /// <summary>New name, email address or role of an existing account.</summary>
    public class UpdateUserRequestDTO : UserFormDTO
    {
    }
}
