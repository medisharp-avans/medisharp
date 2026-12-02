using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations
{
    public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
    {
        public void Configure(EntityTypeBuilder<Appointment> builder)
        {
            builder.HasKey(a => a.Id);

            builder.Property(a => a.PatientId)
                .IsRequired();

            builder.HasOne(a => a.Patient)
                .WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(a => a.SpecialistId)
                .IsRequired();

            builder.HasOne(a => a.Specialist)
                .WithMany(s => s.Appointments)
                .HasForeignKey(a => a.SpecialistId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(a => a.Referral)
                .WithOne(r => r.Appointment)
                .HasForeignKey<Appointment>(a => a.ReferralId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Property(a => a.StartTime)
                .IsRequired();

            builder.Property(a => a.EndTime)
                .IsRequired();

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Appointments_EndTime",
                "[EndTime] > [StartTime]"));

            // Two planned appointments can never start at the same time with the same specialist.
            // Cancelled appointments are left out, so their time slot can be booked again (AC-AFS-04a_1).
            builder.HasIndex(a => new { a.SpecialistId, a.StartTime })
                .IsUnique()
                .HasFilter("[Status] <> N'Geannuleerd' AND [Status] <> N'TeLaatGeannuleerd'");

            // A fixed length instead of nvarchar(max), because the filtered unique index above reads this column.
            builder.Property(a => a.Status)
                .IsRequired()
                .HasMaxLength(30)
                .HasConversion<string>();
        }
    }
}