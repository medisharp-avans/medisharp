namespace Server.Exceptions
{
    /// <summary>
    /// Another account already uses this email address; every account needs its own, because it is the login name.
    /// A subclass of <see cref="InvalidOperationException"/>, so ApiExceptionHandler answers 409 Conflict with this message.
    /// Deactivated accounts keep their email address, so it cannot be reused for a new account either.
    /// </summary>
    public class DuplicateEmailException : InvalidOperationException
    {
        public const string DefaultMessage = "Er bestaat al een account met dit e-mailadres.";

        public DuplicateEmailException()
            : base(DefaultMessage)
        {
        }

        public DuplicateEmailException(Exception innerException)
            : base(DefaultMessage, innerException)
        {
        }
    }
}
