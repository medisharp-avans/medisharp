namespace Server.Models.Enums.Privacy
{
    /// <summary>What a user did with a piece of data, as recorded in the audit trail (PRI-02).</summary>
    public enum AuditAction
    {
        Inzien,

        Toevoegen,

        Wijzigen,

        Verwijderen
    }
}
