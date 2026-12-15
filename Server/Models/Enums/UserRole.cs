namespace Server.Models.Enums
{
    public enum UserRole
    {
        Patient,
        Huisarts,
        Specialist,
        Ziekenhuismedewerker,
        Systeembeheerder,
        // Last on purpose: the role is stored as a number, so inserting it earlier would change existing users.
        Administratiemedewerker
    }
}
