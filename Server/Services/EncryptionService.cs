using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Server.Exceptions;
using Server.Services.InterFaces;

namespace Server.Services
{
    public class EncryptionService(IDataProtectionProvider provider) : IEncryptionService
    {
        public string Encrypt(string value, string purpose)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("De waarde mag niet leeg zijn.", nameof(value));

            try
            {
                var protector = provider.CreateProtector(purpose);
                return protector.Protect(value);
            }
            catch (CryptographicException ex)
            {
                throw new EncryptionException("Het versleutelen van de waarde is mislukt.", ex);
            }
        }

        public string Decrypt(string encryptedValue, string purpose)
        {
            if (string.IsNullOrWhiteSpace(encryptedValue))
                throw new ArgumentException("De versleutelde waarde mag niet leeg zijn.", nameof(encryptedValue));

            try
            {
                var protector = provider.CreateProtector(purpose);
                return protector.Unprotect(encryptedValue);
            }
            catch (CryptographicException ex)
            {
                throw new EncryptionException("Het ontsleutelen van de waarde is mislukt.", ex);
            }
        }
    }
}