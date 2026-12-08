
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Server.Data;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.TestDb
{
    public static class TestEncryptionService
    {
        public static readonly IEncryptionService Instance =
            new EncryptionService(new EphemeralDataProtectionProvider());

        public static string Encrypt(
            AppDbContext dbContext,
            string value,
            string purpose)
        {
            var connectionString = dbContext.Database
                .GetDbConnection()
                .ConnectionString;

            var services = new ServiceCollection();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(connectionString));

            services.AddDataProtection()
                .SetApplicationName("Medisharp")
                .PersistKeysToDbContext<AppDbContext>();

            services.AddScoped<IEncryptionService, EncryptionService>();

            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();

            var encryptionService = scope.ServiceProvider
                .GetRequiredService<IEncryptionService>();

            return encryptionService.Encrypt(value, purpose);
        }
    }
}
