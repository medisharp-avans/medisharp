using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Server.Options;
using Server.Data;
using Server.Data.Interceptors;
using Server.Services.Claims;
using Server.Services.Interfaces;
using Server.Services.Interfaces.Claims;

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
            // Database 
            // Data protection for encrypting sensitive data, such as email codes
            services.AddDataProtection()
                .SetApplicationName("Medisharp")
                .PersistKeysToDbContext<AppDbContext>();
                
            // Shared
            services.AddSingleton(TimeProvider.System);
            services.AddMemoryCache();
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<ICalculateService, CalculateService>();
            services.AddScoped<IEncryptionService, EncryptionService>();

            // AFS: appointments, planning and calendar sync
            services.AddScoped<IAppointmentService, AppointmentService>();
            services.AddScoped<IAppointmentNotificationService, AppointmentNotificationService>();
            services.AddScoped<IPlanningService, PlanningService>();
            services.AddScoped<IAgendaService, CalendarSyncService>();
            services.AddHostedService<CalendarBackgroundWorker>();
            services.AddHttpClient("Ical", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false
            });

            // DEC: claims and the insurer API. InsurerOptions.UseFake picks the stand-in, because the real API does not exist yet.
            services.AddScoped<IClaimService, ClaimService>();
            services.AddScoped<IClaimProcessingService, ClaimProcessingService>();
            services.AddScoped<InvoiceService>();
            services.AddHttpClient<HttpInsurerClient>((provider, client) =>
            {
                var insurer = provider.GetRequiredService<IOptions<InsurerOptions>>().Value;
                client.BaseAddress = new Uri(insurer.BaseUrl.TrimEnd('/') + "/");
                client.Timeout = TimeSpan.FromSeconds(insurer.TimeoutSeconds);
            });
            services.AddSingleton<FakeInsurerClient>();
            services.AddScoped<IInsurerClient>(provider =>
                provider.GetRequiredService<IOptions<InsurerOptions>>().Value.UseFake
                    ? provider.GetRequiredService<FakeInsurerClient>()
                    : provider.GetRequiredService<HttpInsurerClient>());
            services.AddHostedService<InsurerBackgroundWorker>();

            // HUI: general practitioner (GP) portal
            services.AddScoped<IReferralIntakeService, ReferralIntakeService>();
            services.AddScoped<IPrescriptionService, PrescriptionService>();

            // PAT: patient protal
            services.AddScoped<IDossierService, DossierService>();
            
            // PRI: login with email code and password
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

            // BEH: System controls
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddScoped<AuditSaveChangesInterceptor>();
            services.AddScoped<IAuditService, AuditService>();

            return services;
        }
    }
}
