using System.Security.Cryptography;
using System.Text;

namespace Server.Data.DevelopmentSeed;

// Invitations and system notifications.
internal sealed partial class DevelopmentSeedBuilder
{
    /// <summary>Invitations to create an account for patients without one (PAT-06): open, expired and used.</summary>
    private void AddInvitations()
    {
        var withoutAccount = _patients.Where(p => p.IsTemporaryPatient && !p.IsEmergencyRegistration).ToList();
        for (var i = 0; i < withoutAccount.Count; i++)
        {
            var sentAt = _now.AddDays(i == 1 ? -20 : -2);
            db.Invitations.Add(new Invitation
            {
                Patient = withoutAccount[i],
                Email = withoutAccount[i].Email!,
                TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"dev-invitation-{i}"))),
                SentAt = sentAt,
                ExpiresAt = sentAt.AddDays(14),
                UsedAt = i == 2 ? sentAt.AddDays(1) : null
            });
        }
    }


    /// <summary>Announcements of the system administrator (BEH-06): sent, planned and still a draft.</summary>
    private void AddSystemNotifications()
    {
        db.SystemNotifications.AddRange(
            new SystemNotification
            {
                CreatedBy = _adminUser,
                Title = "Onderhoud afgerond",
                Message = "Het onderhoud van afgelopen weekend is afgerond (ontwikkeldata).",
                SentAt = _now.AddDays(-6)
            },
            new SystemNotification
            {
                CreatedBy = _adminUser,
                Title = "Gepland onderhoud",
                Message = "Komende zaterdag is het systeem een uur niet bereikbaar (ontwikkeldata).",
                ScheduledUpdateAt = _now.AddDays(4),
                SentAt = _now.AddDays(-1)
            },
            new SystemNotification
            {
                CreatedBy = _adminUser,
                Title = "Nieuwe versie gepland",
                Message = "Volgende week komt er een nieuwe versie met verbeteringen (ontwikkeldata).",
                ScheduledUpdateAt = _now.AddDays(9)
            });
    }
}
