using Server.Services.Interfaces;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Server.Data.Utils;

namespace Server.Data;

/// <summary>
/// One-time command for production, which has no seeded accounts: creates one login per user role,
/// each with its own random password that is shown once. Run it in the server container (README 2.10):
/// <c>dotnet Server.dll create-accounts "mailbox+{role}@example.com"</c>.
/// An account whose email address already exists is skipped and never changed, so running it again is safe.
/// </summary>
public static class CreateAccountsCommand
{
    public const string Name = "create-accounts";

    private const int PasswordLength = 20;

    // No look-alikes (0/O, 1/l/I) and no '$' or ';', so a password can be typed over without mistakes.
    private const string PasswordCharacters =
        "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!#%*+-=?@_";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        if (args is not [var template] || !RoleAccounts.IsValidTemplate(template.Trim()))
        {
            Console.Error.WriteLine($"Gebruik: dotnet Server.dll {Name} \"mailbox+{RoleAccounts.RolePlaceholder}@example.com\"");
            Console.Error.WriteLine($"{RoleAccounts.RolePlaceholder} wordt per rol vervangen door: " +
                string.Join(", ", RoleAccounts.All.Select(a => a.EmailName)) + ".");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var users = new Dictionary<UserRole, User>();
        var created = new List<(User User, string Password)>();

        foreach (var (role, emailName, lastName) in RoleAccounts.All)
        {
            var email = template.Trim().Replace(RoleAccounts.RolePlaceholder, emailName);
            var existing = await db.Users
                .Include(u => u.GeneralPractitionerDetails)
                .FirstOrDefaultAsync(u => u.Email == email);

            if (existing is not null)
            {
                var note = existing.Role == role ? "" : $" (met rol {existing.Role}, niet {role})";
                Console.WriteLine($"Overgeslagen: {email} bestaat al{note} en is niet aangepast.");
                users[role] = existing;
                continue;
            }

            var password = RandomNumberGenerator.GetString(PasswordCharacters, PasswordLength);
            var user = new User { Email = email, FirstName = "Medisharp", LastName = lastName, Role = role };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);

            users[role] = user;
            created.Add((user, password));
        }

        if (created.Count == 0)
        {
            Console.WriteLine("Alle accounts bestaan al. Er is niets aangemaakt.");
            return 0;
        }

        AddDetails(created.Select(c => c.User), users, scope.ServiceProvider.GetRequiredService<IEncryptionService>());
        await db.SaveChangesAsync();

        Console.WriteLine();
        Console.WriteLine("Aangemaakt. Bewaar deze wachtwoorden nu in de wachtwoordmanager: ze worden niet opnieuw getoond.");
        foreach (var (user, password) in created)
            Console.WriteLine($"  {user.Role,-24} {user.Email,-45} {password}");

        return 0;
    }

    /// <summary>A new GP, specialist or patient also needs its own record, linked to the user.</summary>
    private static void AddDetails(IEnumerable<User> newUsers, Dictionary<UserRole, User> users, IEncryptionService encryption)
    {
        foreach (var user in newUsers)
        {
            switch (user.Role)
            {
                case UserRole.Huisarts:
                    user.GeneralPractitionerDetails = new GeneralPractitioner();
                    break;
                case UserRole.Specialist:
                    user.SpecialistDetails = new Specialist { Specialism = Specialism.Algemeen };
                    break;
                case UserRole.Patient:
                    user.PatientDetails = new Patient
                    {
                        Bsn = "000000009", // fictitious, fails the BSN check so it never matches a real person
                        Email = user.Email,
                        // A role mismatch on the GP address leaves the patient without a GP instead of linking a wrong one.
                        GeneralPractitioner = users[UserRole.Huisarts].GeneralPractitionerDetails,
                        EncryptedPolicyNumber = encryption.Encrypt("TEST-0001", "PatientPolicyNumbers")
                    };
                    break;
            }
        }
    }
}
