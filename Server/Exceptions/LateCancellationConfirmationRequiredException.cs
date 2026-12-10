namespace Server.Exceptions
{
    /// <summary>
    /// A patient cancels less than 24 hours before the appointment without confirming that the costs
    /// are for them (AC-AFS-04a_5). Nothing is changed; the controller turns this into a 409
    /// with <c>requiresConfirmation = true</c>, so the client can show the warning first.
    /// </summary>
    public class LateCancellationConfirmationRequiredException : Exception
    {
        public LateCancellationConfirmationRequiredException()
        {
        }

        public LateCancellationConfirmationRequiredException(string message)
            : base(message)
        {
        }

        public LateCancellationConfirmationRequiredException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
