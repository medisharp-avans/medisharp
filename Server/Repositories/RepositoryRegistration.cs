using Server.Repositories.Claims;
using Server.Repositories.Interfaces;
using Server.Repositories.Interfaces.Claims;
using Server.Repositories.PatientPortal;

namespace Server.Repositories
{
    /// <summary>
    /// Provides extension methods for registering repository dependencies in the dependency injection container.
    /// </summary>
    public static class RepositoryRegistration
    {
        /// <summary>
        /// Registers all application repositories and the generic repository implementation.
        /// Call this from <c>Program.cs</c> using: <c>builder.Services.AddRegisteredRepositories();</c>
        /// </summary>
        /// <param name="repositories">The service collection to add the repository registrations to.</param>
        /// <returns>The same service collection instance, enabling method chaining.</returns>
        public static IServiceCollection AddRegisteredRepositories(this IServiceCollection repositories)
        {
            // Shared
            repositories.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            repositories.AddScoped<IUserRepository, UserRepository>();
            repositories.AddScoped<ITreatmentCodeRepository, TreatmentCodeRepository>();

            // AFS: appointments, planning and calendar sync
            repositories.AddScoped<IAppointmentRepository, AppointmentRepository>();
            repositories.AddScoped<IReferralRepository, ReferralRepository>();
            repositories.AddScoped<IPlanningRepository, PlanningRepository>();
            repositories.AddScoped<ICalendarEventRepository, CalendarEventRepository>();
            repositories.AddScoped<ICalendarConnectionRepository, CalendarConnectionRepository>();

            // DEC: claims and invoices
            repositories.AddScoped<IClaimRepository, ClaimRepository>();
            repositories.AddScoped<IInvoiceRepository, InvoiceRepository>();

            // PAT: patient portal
            repositories.AddScoped<IPrescriptionRepository, PrescriptionRepository>();

            // PRI: login sessions
            repositories.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

            // BEH: System controls
            repositories.AddScoped<IAuditLogRepository, AuditLogRepository>();

            // PAT: patient portal
            repositories.AddScoped<IPatientRepository, PatientRepository>();
            
            return repositories;
        }
    }
}
