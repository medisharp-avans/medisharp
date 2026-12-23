using System.ComponentModel.DataAnnotations;

namespace Server.Options
{
    /// <summary>The backup schedule and the retention periods (BEH-05) from the "Backup" configuration section.</summary>
    public class BackupOptions
    {
        public const string SectionName = "Backup";

        /// <summary>
        /// Folder for the backup files. Empty means that no schedule is set up, so no backups are made or deleted.
        /// Every environment needs its own folder: expired backups in it are deleted.
        /// </summary>
        public string Directory { get; set; } = string.Empty;

        /// <summary>Dutch time after which the backup of the day is made.</summary>
        public TimeOnly Time { get; set; } = new(3, 0);

        /// <summary>How many days a daily backup is kept.</summary>
        [Range(1, 3650)]
        public int DailyRetentionDays { get; set; } = 10;

        /// <summary>How many months a monthly backup is kept.</summary>
        [Range(1, 120)]
        public int MonthlyRetentionMonths { get; set; } = 10;

        /// <summary>How many years a yearly backup is kept.</summary>
        [Range(1, 100)]
        public int YearlyRetentionYears { get; set; } = 10;
    }
}
