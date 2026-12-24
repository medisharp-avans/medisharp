using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Appointments
{
    /// <summary>Maps <see cref="Note"/> to the table notes.</summary>
    public class NoteConfiguration : IEntityTypeConfiguration<Note>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Note> builder)
        {
            builder.ToTable("notes");

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.AppointmentId).HasColumnName("appointment_id");
            builder.Property(x => x.Text).HasColumnName("text").IsRequired();
            builder.Property(x => x.IsVisibleToGp).HasColumnName("is_visible_to_gp");
            builder.Property(x => x.CreatedAt).HasColumnName("created_at");
            builder.Property(x => x.LastModifiedAt).HasColumnName("last_modified_at");

            builder.HasOne(x => x.Appointment).WithMany(x => x.Notes).HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
