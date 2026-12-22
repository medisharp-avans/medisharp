using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Server.Data
{
    /// <summary>
    /// EF Core database context for MediSharp.
    /// </summary>
    public class AppDbContext(DbContextOptions<AppDbContext> options)
        : DbContext(options), IDataProtectionKeyContext
    {
        // Shared: users and their roles, and the treatment codes (used by AFS and DEC)
        public DbSet<User> Users { get; set; }
        public DbSet<Patient> Patients { get; set; }
        public DbSet<Specialist> Specialists { get; set; }
        public DbSet<GeneralPractitioner> GeneralPractitioners { get; set; }
        public DbSet<AdministrationEmployee> AdministrationEmployee { get; set; }
        public DbSet<TreatmentCode> TreatmentCodes { get; set; }

        // AFS: appointments, planning and calendar sync
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<ExternalCalendarEvent> ExternalCalendarEvents { get; set; }
        public DbSet<Attachment> Attachments { get; set; }
        public DbSet<ResearchResult> ResearchResults { get; set; }
        public DbSet<Prescription> Prescriptions { get; set; }
        // Keys that encrypt the calendar links; required by IDataProtectionKeyContext
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<ResearchResult> ResearchResults { get; set; }

        // DEC: claims and invoices
        public DbSet<Claim> Claims { get; set; }
        public DbSet<ClaimBatch> ClaimBatches { get; set; }
        public DbSet<ClaimLine> ClaimLines { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceLine> InvoiceLines { get; set; }
        public DbSet<PaymentPlan> PaymentPlans { get; set; }
        public DbSet<PaymentReminder> PaymentReminders { get; set; }

        // HUI: referrals from the general practitioner
        public DbSet<Referral> Referrals { get; set; }

        // PRI: login sessions
        public DbSet<RefreshToken> RefreshTokens { get; set; }

        public DbSet<Note> Notes { get; set; }
        public DbSet<EmailMessage> EmailMessages { get; set; }
        public DbSet<Allergy> Allergies { get; set; }
        public DbSet<Medication> Medications { get; set; }
        public DbSet<Invitation> Invitations { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<UserPermission> UserPermissions { get; set; }
        public DbSet<SystemNotification> SystemNotifications { get; set; }
        public DbSet<ConsultationRequest> ConsultationRequests { get; set; }
        public DbSet<Backup> Backups { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Picks up every IEntityTypeConfiguration in Data/Configurations
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }
    }
}
