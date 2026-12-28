using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using SecurityClaim = System.Security.Claims.Claim;
using SecurityClaimTypes = System.Security.Claims.ClaimTypes;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Server.Data;
using Server.Extensions;

namespace Server.Tests.Utils;

/// <summary>Starts the real application pipeline against the database prepared by DatabaseTestBase.</summary>
public class ReferralTestApi(WebApplication app) : IAsyncDisposable
{
    private const string Issuer = "ReferralApiTests";
    private const string Audience = "ReferralApiTestClient";
    private const string SigningKey = "referral-api-tests-signing-key-for-isolated-test-hosts-only";

    /// <param name="settings">Extra configuration, for example <c>SMTP:PickupDirectory</c> to read the login code.</param>
    public static async Task<ReferralTestApi> StartAsync(string environment = "Development",
        string? attachmentPath = null, ILoggerProvider? logger = null, bool? autoSchedulingEnabled = null,
        IDictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = environment
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = TestSettings.ConnectionString,
            ["Database:ApplyMigrationsOnStartup"] = "false",
            ["JWT:Issuer"] = Issuer,
            ["JWT:Audience"] = Audience,
            ["JWT:Token"] = SigningKey,
            ["PasswordReset:ClientUrl"] = TestSettings.ClientUrl,
            ["Attachments:StoragePath"] = attachmentPath,
            ["RateLimit:Enabled"] = "false"
        });
        if (autoSchedulingEnabled.HasValue)
            builder.Configuration[$"{FeatureFlags.SectionName}:{Feature.AppointmentAutoScheduling}"] =
                autoSchedulingEnabled.Value.ToString();
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        TestLog.ConfigureApiLogging(builder.Logging, logger);
        var app = await Program.BuildApplicationAsync(builder);
        try
        {
            await app.StartAsync();
            return new ReferralTestApi(app);
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    public HttpClient CreateClient(UserRole? role = null, int? userId = null)
    {
        var client = app.GetTestClient();
        if (role is null) return client;
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = userId ?? db.Users.Where(user => user.Role == role)
            .OrderBy(user => user.Id).Select(user => user.Id).First();
        var jwt = new JwtSecurityToken(Issuer, Audience,
                [
                    new SecurityClaim(SecurityClaimTypes.NameIdentifier, id.ToString()),
                    new SecurityClaim(SecurityClaimTypes.Role, role.ToString()!)
                ],
                expires: DateTime.UtcNow.AddMinutes(5),
                signingCredentials: new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                    SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(jwt));
        return client;
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
