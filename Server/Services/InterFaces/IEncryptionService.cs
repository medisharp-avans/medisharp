namespace Server.Services.InterFaces
{
    public interface IEncryptionService
    {
        string Encrypt(string value, string purpose);
        string Decrypt(string encryptedValue, string purpose);
    }
}
