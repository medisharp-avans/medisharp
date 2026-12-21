using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations
{
    /// <summary>Maps <see cref="EmailMessage"/> to the table email_messages.</summary>
    public class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<EmailMessage> builder)
        {
            builder.ToTable("email_messages", table =>
            {
                table.HasCheckConstraint("CK_email_messages_type", DbEnum<EmailType>.CheckSql("type"));
            });

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.AppointmentId).HasColumnName("appointment_id");
            builder.Property(x => x.InvoiceId).HasColumnName("invoice_id");
            builder.Property(x => x.RecipientEmail).HasColumnName("recipient_email").HasMaxLength(254).IsRequired();
            builder.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(200).IsRequired();
            builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(50).HasConversion<string>();
            builder.Property(x => x.SentAt).HasColumnName("sent_at");

            builder.HasOne(x => x.Appointment).WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
