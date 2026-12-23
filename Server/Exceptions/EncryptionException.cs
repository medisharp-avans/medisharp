namespace Server.Exceptions
{
    public class EncryptionException(string message, Exception innerException)
        : Exception(message, innerException);
}
