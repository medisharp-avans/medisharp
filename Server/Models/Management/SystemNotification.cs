
namespace Server.Models.Management
{
    /// <summary>Announcement to users, BEH-06 (table system_notifications).</summary>
    public class SystemNotification
    {
        public int Id { get; set; }

        public int CreatedById { get; set; }

        public User CreatedBy { get; set; } = null!;

        public string Title { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public DateTime? ScheduledUpdateAt { get; set; }

        public DateTime? SentAt { get; set; }
    }
}
