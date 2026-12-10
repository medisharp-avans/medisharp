namespace Server.Exceptions
{
    /// <summary>
    /// The appointment can no longer be cancelled or rescheduled, for example because it is in the past
    /// or already cancelled. The controller turns this into a 409.
    /// </summary>
    public class AppointmentNotChangeableException : Exception
    {
        public AppointmentNotChangeableException()
        {
        }

        public AppointmentNotChangeableException(string message)
            : base(message)
        {
        }

        public AppointmentNotChangeableException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
