namespace Server.Services.Interfaces
{
    public interface IEncryptionService
    {
        string Encrypt(string value, string purpose);
        string Decrypt(string encryptedValue, string purpose);
    }
}
