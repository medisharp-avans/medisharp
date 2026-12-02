namespace Server.Models.Enums
{
    public enum UserRole
    {
        Patient,
        Huisarts,
        Specialist,
        Ziekenhuismedewerker,
        Systeembeheerder
    }

    public static class UserRoles
    {
        public const string Patient = "Patient";
        public const string Specialist = "Specialist";
        public const string Huisarts = "Huisarts";
        public const string Ziekenhuismedewerker = "Ziekenhuismedewerker";
    }
}
