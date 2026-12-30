using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Privacy
{
    /// <summary>
    /// Filters, search, sort and page for the audit trail (PRI-02). Every option is optional.
    /// <see cref="PagedQuery.Search"/> looks at the user, the kind of data and the details; without a sort
    /// column the newest lines come first. <see cref="PagedQuery.SortBy"/> accepts Timestamp, User, Role,
    /// Action, Entity and Patient.
    /// </summary>
    public class AuditLogQueryDTO : PagedQuery, IValidatableObject
    {
        /// <summary>Only lines about this patient.</summary>
        public int? PatientId { get; set; }

        /// <summary>Only lines about a patient whose name or email address contains this text.</summary>
        [StringLength(100)]
        public string? Patient { get; set; }

        /// <summary>Only lines of this user.</summary>
        public int? UserId { get; set; }

        /// <summary>
        /// Only lines of a user whose name or email address contains this text. The email address stored
        /// on the line counts too, so a user who has since been removed can still be found.
        /// </summary>
        [StringLength(100)]
        public string? User { get; set; }

        /// <summary>Only this action: Inzien, Toevoegen, Wijzigen or Verwijderen.</summary>
        public AuditAction? Action { get; set; }

        /// <summary>Only this kind of data, for example <c>Patient</c> or <c>Appointment</c>.</summary>
        [StringLength(100)]
        public string? EntityType { get; set; }

        /// <summary>Only lines from this moment (UTC), inclusive.</summary>
        public DateTime? From { get; set; }

        /// <summary>Only lines before this moment (UTC), exclusive.</summary>
        public DateTime? To { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (From is not null && To is not null && From > To)
                yield return new ValidationResult("De begindatum ligt na de einddatum.", [nameof(From), nameof(To)]);
        }
    }
}
