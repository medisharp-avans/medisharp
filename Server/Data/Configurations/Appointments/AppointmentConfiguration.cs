using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Appointments
{
    public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
    {
        public void Configure(EntityTypeBuilder<Appointment> builder)
        {
            builder.HasKey(a => a.Id);

            builder.HasOne(a => a.Patient)
                .WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(a => a.Specialist)
                .WithMany(s => s.Appointments)
                .HasForeignKey(a => a.SpecialistId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(a => a.Referral)
                .WithOne(r => r.Appointment)
                .HasForeignKey<Appointment>(a => a.ReferralId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(a => a.TreatmentCodeDetails)
                .WithMany()
                .HasForeignKey(a => a.TreatmentCode)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(a => a.TreatmentCode).IsRequired().HasMaxLength(20);
            builder.Property(a => a.Type).IsRequired().HasMaxLength(20);

            builder.HasOne(a => a.CancelledBy)
                .WithMany()
                .HasForeignKey(a => a.CancelledById)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(a => a.StartTime).IsRequired();
            builder.Property(a => a.TreatmentCode).HasColumnName("care_code").HasMaxLength(20);
            builder.HasOne(a => a.TreatmentCodeDetails)
                .WithMany()
                .HasForeignKey(a => a.TreatmentCode)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(a => a.EndTime).IsRequired();
            builder.Property(a => a.IsAutoScheduled).HasColumnName("is_auto_scheduled").HasDefaultValue(false);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Appointments_EndTime", "[EndTime] > [StartTime]"));

            // Two planned appointments can never start at the same time with the same specialist.
            // Cancelled appointments are left out, so their time slot can be booked again (AC-AFS-04a_1).
            builder.HasIndex(a => new { a.SpecialistId, a.StartTime })
                .IsUnique()
                .HasFilter("[Status] <> N'Geannuleerd' AND [Status] <> N'TeLaatGeannuleerd'");

            // A fixed length instead of nvarchar(max), because the filtered unique index above reads this column.
            // Concurrency token: an update only succeeds while the status is still what was read, so two people
            // cancelling the same appointment at the same time cannot both succeed (CR 2.6).
            builder.Property(a => a.Status)
                .IsRequired()
                .IsConcurrencyToken()
                .HasMaxLength(30)
                .HasConversion<string>();
        }
    }
}
