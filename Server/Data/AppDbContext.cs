
using Microsoft.EntityFrameworkCore;
using Server.Data.Configurations;
using Server.Data.SeedData;
using Server.Models;

namespace Server.Data
{
    /// <summary>
    /// EF Core database context for MediSharp.
    /// </summary>
    public class AppDbContext(DbContextOptions<AppDbContext> options)
        : DbContext(options)
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Patient> Patients { get; set; }
        public DbSet<Specialist> Specialists { get; set; }
        public DbSet<GeneralPractitioner> GeneralPractitioners { get; set; }
        public DbSet<Referral> Referrals { get; set; }
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<TreatmentCode> TreatmentCodes { get; set; }
        public DbSet<Availability> Availabilities { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<Attachment> Attachments { get; set; }
        public DbSet<ReferralOption> ReferralOptions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfiguration(new RefreshTokenConfiguration());
            modelBuilder.ApplyConfiguration(new AttachmentConfiguration());

            // User configuratie: inloggen gaat op e-mailadres, dus die moet uniek zijn
            modelBuilder.Entity<User>(e =>
            {
                e.HasIndex(u => u.Email).IsUnique();
            });

            // TreatmentCode configuratie
            modelBuilder.Entity<TreatmentCode>(e =>
            {
                e.Property(t => t.Cost)
                    .HasPrecision(10, 2);
                e.HasData(TreatmentSeedData.Read());
            });

            modelBuilder.Entity<ReferralOption>(e =>
            {
                e.HasKey(option => new { option.Category, option.Name });
                e.Property(option => option.Category).HasMaxLength(20);
                e.Property(option => option.Name).HasMaxLength(100);
                e.HasData(
                    new ReferralOption("Medication", "Amoxicilline"), new ReferralOption("Medication", "Ibuprofen"),
                    new ReferralOption("Medication", "Metformine"), new ReferralOption("Medication", "Omeprazol"),
                    new ReferralOption("Medication", "Paracetamol"), new ReferralOption("Allergy", "Amoxicilline"),
                    new ReferralOption("Allergy", "Huisstofmijt"), new ReferralOption("Allergy", "Kippenei"),
                    new ReferralOption("Allergy", "Koemelk"), new ReferralOption("Allergy", "Latex"),
                    new ReferralOption("Allergy", "Pinda"), new ReferralOption("Allergy", "Sesamzaad"),
                    new ReferralOption("Allergy", "Soja"));
            });

            // Patient relaties
            modelBuilder.Entity<Patient>(e =>
            {
                e.HasIndex(p => p.Bsn).IsUnique();
                e.HasIndex(p => p.LastName);
                e.Property(p => p.Bsn).IsUnicode(false);
                e.Property(p => p.FirstName).IsConcurrencyToken();
                e.Property(p => p.NamePrefix).IsConcurrencyToken();
                e.Property(p => p.LastName).IsConcurrencyToken();
                e.Property(p => p.PostalCode).IsConcurrencyToken();
                e.Property(p => p.HouseNumber).IsConcurrencyToken();
                e.Property(p => p.PhoneNumber).IsConcurrencyToken();
                e.Property(p => p.Email).IsConcurrencyToken();
                // User - Patient (1-op-1)
                e.HasOne(p => p.User)
                    .WithOne(u => u.PatientDetails)
                    .HasForeignKey<Patient>(p => p.UserId)
                    .OnDelete(DeleteBehavior.NoAction);

                // GeneralPractitioner - Patient (1-op-veel)
                e.HasOne(p => p.GeneralPractitioner)
                    .WithMany(g => g.Patients)
                    .HasForeignKey(p => p.GeneralPractitionerId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // Specialist relaties
            modelBuilder.Entity<Specialist>(e =>
            {
                // User - Specialist (1-op-1)
                e.HasOne(s => s.User)
                    .WithOne(u => u.SpecialistDetails)
                    .HasForeignKey<Specialist>(s => s.UserId)
                    .OnDelete(DeleteBehavior.NoAction);

                e.HasMany(s => s.Availabilities)
                    .WithOne(a => a.Specialist)
                    .HasForeignKey(a => a.SpecialistId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // GeneralPractitioner relaties
            modelBuilder.Entity<GeneralPractitioner>(e =>
            {
                // User - GeneralPractitioner (1-op-1)
                e.HasOne(g => g.User)
                    .WithOne(u => u.GeneralPractitionerDetails)
                    .HasForeignKey<GeneralPractitioner>(g => g.UserId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // Referral relaties
            modelBuilder.Entity<Referral>(e =>
            {
                e.HasIndex(r => new { r.Status, r.CreatedAt });
                // Patient - Referral (1-op-veel)
                e.HasOne(r => r.Patient)
                    .WithMany(p => p.Referrals)
                    .HasForeignKey(r => r.PatientId)
                    .OnDelete(DeleteBehavior.NoAction);

                // GeneralPractitioner - Referral (1-op-veel)
                e.HasOne(r => r.GeneralPractitioner)
                    .WithMany(g => g.Referrals)
                    .HasForeignKey(r => r.GeneralPractitionerId)
                    .OnDelete(DeleteBehavior.NoAction);

                // Specialist - PreferredSpecialist (1-op-veel)
                e.HasOne(r => r.PreferredSpecialist)
                    .WithMany()
                    .HasForeignKey(r => r.PreferredSpecialistId)
                    .OnDelete(DeleteBehavior.NoAction);

                // TreatmentCode - Referral (1-op-veel)
                e.HasOne(r => r.TreatmentCodeDetails)
                    .WithMany()
                    .HasForeignKey(r => r.TreatmentCode)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // Appointment relaties
            modelBuilder.Entity<Appointment>(e =>
            {
                // Patient - Appointment (1-op-veel)
                e.HasOne(a => a.Patient)
                    .WithMany(p => p.Appointments)
                    .HasForeignKey(a => a.PatientId)
                    .OnDelete(DeleteBehavior.NoAction);

                // Specialist - Appointment (1-op-veel)
                e.HasOne(a => a.Specialist)
                    .WithMany(s => s.Appointments)
                    .HasForeignKey(a => a.SpecialistId)
                    .OnDelete(DeleteBehavior.NoAction);

                // Referral - Appointment (1-op-1, optioneel)
                e.HasOne(a => a.Referral)
                    .WithOne(r => r.Appointment)
                    .HasForeignKey<Appointment>(a => a.ReferralId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.NoAction);

                e.HasIndex(a => new { a.SpecialistId, a.StartTime })
                    .IsUnique();
            });


        }
    }
}
