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

    public static class UserRoles
    {
        public const string Patient = "Patient";
        public const string Specialist = "Specialist";
        public const string Huisarts = "Huisarts";
        public const string Ziekenhuismedewerker = "Ziekenhuismedewerker";
    }
}
