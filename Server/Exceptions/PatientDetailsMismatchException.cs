namespace Server.Exceptions;

/// <summary>A referral conflicts with the demographics registered under the submitted BSN.</summary>
public class PatientDetailsMismatchException() : Exception("Patient details conflict with the existing registration.")
{
}
