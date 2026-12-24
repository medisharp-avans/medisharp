namespace Server.Models.Management
{
    /// <summary>A backup file of the data, BEH-05 (table backups).</summary>
    public class Backup
    {
        public int Id { get; set; }

        public BackupType Type { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public string FilePath { get; set; } = string.Empty;

        public DateTime? DeletedAt { get; set; }
    }
}
