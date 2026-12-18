using Server.Models.Enums;

namespace Server.Data;

/// <summary>
/// The account per user role that the acceptance seeder and the production create-accounts command make.
/// EmailName replaces {role} in the email template (README 2.8 and 2.10).
/// </summary>
internal static class RoleAccounts
{
    public const string RolePlaceholder = "{role}";

    public static readonly (UserRole Role, string EmailName, string LastName)[] All =
    [
        (UserRole.Huisarts, "huisarts", "Huisarts"),
        (UserRole.Specialist, "specialist", "Specialist"),
        (UserRole.Patient, "patient", "Patiënt"),
        (UserRole.Ziekenhuismedewerker, "ziekenhuismedewerker", "Ziekenhuismedewerker"),
        (UserRole.Administratiemedewerker, "administratiebeheer", "Administratiebeheer"),
        (UserRole.Systeembeheerder, "systeembeheerder", "Systeembeheerder")
    ];

    /// <summary>True when the template is an email address that contains {role}.</summary>
    public static bool IsValidTemplate(string template) =>
        template.Contains(RolePlaceholder) && template.Contains('@');
}
