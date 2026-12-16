namespace Server.Exceptions
{
    /// <summary>
    /// The account is blocked after too many wrong passwords (BEH-03). ApiExceptionHandler turns this into a 423 Locked,
    /// so the client can tell the user to set a new password.
    /// </summary>
    public class AccountLockedException : Exception
    {
        public AccountLockedException()
            : base("The account is locked.")
        {
        }

        public AccountLockedException(string message)
            : base(message)
        {
        }

        public AccountLockedException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
