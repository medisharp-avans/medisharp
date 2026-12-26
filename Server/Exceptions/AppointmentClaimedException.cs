namespace Server.Exceptions
{
    /// <summary>The appointment already has a claim line.</summary>
    public class AppointmentAlreadyClaimedException(int appointmentId)
        : InvalidOperationException($"Deze Afspraak {appointmentId} is al geclaimt.");
}