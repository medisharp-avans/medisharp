using System.Security.Cryptography;

namespace Server.Services
{
    public static class TemporaryPassword
    {
        public const int Length = 20;

        public const string Characters =
            "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!#%*+-=?@_";

        public static string Generate() => RandomNumberGenerator.GetString(Characters, Length);
    }
}
