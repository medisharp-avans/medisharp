using Server.Models.Enums;

namespace Server.Models
{
    public class AuditLog
    {
        public long Id { get; set; }

        /// <summary>Moment of the action (UTC).</summary>
        public DateTime Timestamp { get; set; }

        public int UserId { get; set; }

        /// <summary>Email address of the user at the moment of the action.</summary>
        public string UserEmail { get; set; } = string.Empty;

        /// <summary>Role of the user at the moment of the action.</summary>
        public UserRole UserRole { get; set; }

        public AuditAction Action { get; set; }

        /// <summary>Kind of data, for example <c>Patient</c>, <c>Appointment</c> or <c>Referral</c>.</summary>
        public string EntityType { get; set; } = string.Empty;

        /// <summary>Key of the record, or <c>null</c> when the action was on a list.</summary>
        public string? EntityId { get; set; }

        /// <summary>The patient the data belongs to, or <c>null</c> when it does not belong to one patient.</summary>
        public int? PatientId { get; set; }

        public string? Details { get; set; }
    }
}
