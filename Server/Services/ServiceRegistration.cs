using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Server.Configuration;
using Server.Data;
using Server.Models;
using Server.Services.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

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
            services.AddScoped<IPlanningService, PlanningService>();
            services.AddScoped<IClaimService, ClaimService>();

            // Insurer API (DEC-01). InsurerOptions.UseFake picks the stand-in, because the real API does not exist yet.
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
            services.AddScoped<IClaimProcessingService, ClaimProcessingService>();
            services.AddHostedService<InsurerBackgroundWorker>();

            services.AddMemoryCache();
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
            services.AddScoped<IAuthService, AuthService>();
            return services;
        }
    }
}