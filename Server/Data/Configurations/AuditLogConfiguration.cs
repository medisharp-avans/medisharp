using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations
{
    /// <summary>
    /// Table of the audit trail (PRI-02). It has no foreign keys on purpose: a line must stay
    /// when the user or patient it mentions is removed, and a cascade delete would be refused by the trigger.
    /// </summary>
    public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
    {
        /// <summary>Name of the trigger that refuses every UPDATE and DELETE (AC-PRI-02_2). Created in the migration.</summary>
        public const string PreventChangesTrigger = "TR_AuditLogs_PreventChanges";

        public void Configure(EntityTypeBuilder<AuditLog> builder)
        {
            // EF Core must know about the trigger, otherwise it uses an OUTPUT clause that SQL Server refuses on a table with a trigger.
            builder.ToTable(t => t.HasTrigger(PreventChangesTrigger));

            builder.HasKey(a => a.Id);

            builder.Property(a => a.UserEmail).IsRequired().HasMaxLength(100);
            builder.Property(a => a.UserRole).IsRequired().HasConversion<string>().HasMaxLength(30);
            builder.Property(a => a.Action).IsRequired().HasConversion<string>().HasMaxLength(20);
            builder.Property(a => a.EntityType).IsRequired().HasMaxLength(100);
            builder.Property(a => a.EntityId).HasMaxLength(100);
            builder.Property(a => a.Details).HasMaxLength(1000);

            // The administrator searches by moment, patient and user
            builder.HasIndex(a => a.Timestamp);
            builder.HasIndex(a => new { a.PatientId, a.Timestamp });
            builder.HasIndex(a => new { a.UserId, a.Timestamp });
        }
    }
}
