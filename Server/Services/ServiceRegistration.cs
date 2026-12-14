using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Server.Data;
using Server.Data.Interceptors;
using Server.Models;
using Server.Services.InterFaces;

namespace Server.Services
{
    /// <summary>
    /// Provides extension methods for registering application service dependencies in the dependency injection container.
    /// </summary>
    public static class ServiceRegistration
    {
        /// <summary>
        /// Registers all application services and the system <see cref="TimeProvider"/>.
        /// Call this from <c>Program.cs</c> using: <c>builder.Services.AddRegisteredServices();</c>
        /// </summary>
        /// <param name="services">The service collection to add the service registrations to.</param>
        /// <returns>The same service collection instance, enabling method chaining.</returns>
        public static IServiceCollection AddRegisteredServices(this IServiceCollection services)
        {
            services.AddHttpClient("Ical", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false
            });

            services.AddDataProtection()
                .SetApplicationName("Medisharp")
                .PersistKeysToDbContext<AppDbContext>();

            services.AddSingleton(TimeProvider.System);

            services.AddHostedService<CalendarBackgroundWorker>();

            services.AddScoped<ICalculateService, CalculateService>();
            services.AddScoped<IAgendaService, CalendarSyncService>();
            services.AddScoped<IAppointmentService, AppointmentService>();
            services.AddScoped<IAppointmentNotificationService, AppointmentNotificationService>();
            services.AddScoped<IPlanningService, PlanningService>();

            services.AddMemoryCache();
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
            services.AddScoped<IAuthService, AuthService>();

            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddScoped<AuditSaveChangesInterceptor>();
            services.AddScoped<IAuditService, AuditService>();
            services.AddScoped<IReferralIntakeService, ReferralIntakeService>();
            return services;
        }
    }
}