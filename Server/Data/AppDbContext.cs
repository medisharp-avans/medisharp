using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Claims_and_invoices;

namespace Server.Data
{
    /// <summary>
    /// EF Core database context for MediSharp.
    /// </summary>
    public class AppDbContext(DbContextOptions<AppDbContext> options)
        : DbContext(options), IDataProtectionKeyContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Patient> Patients { get; set; }
        public DbSet<Specialist> Specialists { get; set; }
        public DbSet<GeneralPractitioner> GeneralPractitioners { get; set; }
        public DbSet<Referral> Referrals { get; set; }
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<TreatmentCode> TreatmentCodes { get; set; }
        public DbSet<ExternalCalendarEvent> ExternalCalendarEvents { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<Attachment> Attachments { get; set; }
        public DbSet<ReferralOption> ReferralOptions { get; set; }
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }
        public DbSet<AdministrationEmployee> HospitalEmployees { get; set; }

        // Claims and invoices (DEC)
        public DbSet<Claim> Claims { get; set; }
        public DbSet<ClaimBatch> ClaimBatches { get; set; }
        public DbSet<ClaimLine> ClaimLines { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceLine> InvoiceLines { get; set; }
        public DbSet<PaymentPlan> PaymentPlans { get; set; }
        public DbSet<PaymentReminder> PaymentReminders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Picks up every IEntityTypeConfiguration in Data/Configurations
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }
    }
}
