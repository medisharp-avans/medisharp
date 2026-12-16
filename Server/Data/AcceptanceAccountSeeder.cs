using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Enums;

namespace Server.Data;

/// <summary>
/// Makes sure the acceptance environment (ASPNETCORE_ENVIRONMENT=Staging) has one login per user role.
/// Runs on every start and only adds or updates these accounts, so it never removes data of the testers.
/// The email address and password come from configuration (see README 2.8), never from code.
/// </summary>
public sealed class AcceptanceAccountSeeder(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<AcceptanceAccountSeeder> logger) : IHostedService
{
    private const string RolePlaceholder = "{role}";
    private const int MinLength = 12;

    private static readonly (UserRole Role, string Name, string LastName)[] Accounts =
    [
        (UserRole.Huisarts, "huisarts", "Huisarts"),
        (UserRole.Specialist, "specialist", "Specialist"),
        (UserRole.Patient, "patient", "Patiënt"),
        (UserRole.Ziekenhuismedewerker, "ziekenhuismedewerker", "Ziekenhuismedewerker"),
        (UserRole.Administratiemedewerker, "administratiebeheer", "Administratiebeheer"),
        (UserRole.Systeembeheerder, "systeembeheerder", "Systeembeheerder")
    ];

    private static readonly PasswordHasher<User> PasswordHasher = new();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var emailTemplate = configuration["AcceptanceAccounts:EmailTemplate"]?.Trim() ?? "";
        var password = configuration["AcceptanceAccounts:Password"] ?? "";

        // Wrong settings must not take the whole site down: log an error and continue without the accounts.
        if (!emailTemplate.Contains(RolePlaceholder) || !emailTemplate.Contains('@'))
        {
            logger.LogError("Acceptance accounts not created: ACCEPTANCE_EMAIL_TEMPLATE is missing or is not an address with {Placeholder}.", RolePlaceholder);
            return;
        }

        if (password.Length < MinLength)
        {
            logger.LogError("Acceptance accounts not created: ACCEPTANCE_PASSWORD is missing or shorter than {Length} characters.", MinLength);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var users = new Dictionary<UserRole, User>();
        foreach (var (role, name, lastName) in Accounts)
        {
            var email = emailTemplate.Replace(RolePlaceholder, name);
            users[role] = await EnsureUserAsync(db, email, role, lastName, password, cancellationToken);
        }

        EnsureDetails(users);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Acceptance accounts are up to date.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task<User> EnsureUserAsync(
        AppDbContext db, string email, UserRole role, string lastName, string password,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .Include(u => u.PatientDetails)
            .Include(u => u.SpecialistDetails)
            .Include(u => u.GeneralPractitionerDetails)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            user = new User { Email = email };
            db.Users.Add(user);
        }

        user.FirstName = "Acceptatie";
        user.LastName = lastName;
        user.Role = role;
        user.IsActive = true;
        user.IsLockedOut = false;

        // Only hash again when the configured password changed.
        if (user.PasswordHash.Length == 0 ||
            PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            user.PasswordHash = PasswordHasher.HashPassword(user, password);
        }

        return user;
    }

    /// <summary>A GP, specialist and patient also need their own record, linked to their user.</summary>
    private static void EnsureDetails(Dictionary<UserRole, User> users)
    {
        var gp = users[UserRole.Huisarts].GeneralPractitionerDetails ??= new GeneralPractitioner();

        users[UserRole.Specialist].SpecialistDetails ??= new Specialist { Specialism = Specialism.Cardiologie };

        // A new patient gets the acceptance GP; an existing one keeps what the testers changed.
        var patientUser = users[UserRole.Patient];
        patientUser.PatientDetails ??= new Patient
        {
            Bsn = "000000009", // fictitious
            Email = patientUser.Email,
            PhoneNumber = "0600000000",
            Address = "Acceptatiestraat 1",
            City = "Breda",
            GeneralPractitioner = gp,
            HasInsurance = true
        };
    }
}
