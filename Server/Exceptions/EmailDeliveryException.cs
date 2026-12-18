namespace Server.Exceptions
{
    /// <summary>An email (for example the login code) could not be sent. ApiExceptionHandler turns this into a 503.</summary>
    public class EmailDeliveryException : Exception
    {
        public EmailDeliveryException()
        {
        }

        public EmailDeliveryException(string message)
            : base(message)
        {
        }

        public EmailDeliveryException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
