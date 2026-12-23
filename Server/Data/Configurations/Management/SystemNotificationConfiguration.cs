using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Management
{
    /// <summary>Maps <see cref="SystemNotification"/> to the table system_notifications.</summary>
    public class SystemNotificationConfiguration : IEntityTypeConfiguration<SystemNotification>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<SystemNotification> builder)
        {
            builder.ToTable("system_notifications");

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.CreatedById).HasColumnName("created_by_id");
            builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(150).IsRequired();
            builder.Property(x => x.Message).HasColumnName("message").HasMaxLength(1000).IsRequired();
            builder.Property(x => x.ScheduledUpdateAt).HasColumnName("scheduled_update_at");
            builder.Property(x => x.SentAt).HasColumnName("sent_at");

            builder.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
