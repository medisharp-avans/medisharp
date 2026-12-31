namespace Server.Extensions
{
    public static class Feature
    {
        public const string Login = "login";
        public const string TwoFactor = "twoFactor";
        public const string PasswordReset = "passwordReset";
        public const string Profile = "profile";
        public const string Appointments = "appointments";
        public const string AppointmentAutoScheduling = "appointmentAutoScheduling";
        public const string AppointmentPlanning = "appointmentPlanning";
        public const string AppointmentCancel = "appointmentCancel";
        public const string AppointmentReschedule = "appointmentReschedule";
        public const string CalendarSync = "calendarSync";
        public const string Referrals = "referrals";
        public const string MedicalFile = "medicalFile";
        public const string Patients = "patients";
        public const string MedicalResults = "medicalResults";
        public const string MedicalResultsDownload = "medicalResultsDownload";
        public const string MedicalResultsEdit = "medicalResultsEdit";
        public const string MedicalResultsCreate = "medicalResultsCreate";
        public const string MedicalResultsDelete = "medicalResultsDelete";
        public const string AuditTrail = "auditTrail";
        public const string Claims = "claims";
        public const string ClaimsSubmit = "claimsSubmit";
        public const string Prescriptions = "prescriptions";
        public const string AppointmentNotifications = "appointmentNotifications";
        public const string UserManagement = "userManagement";
    }

    public static class FeatureFlags
    {
        public const string SectionName = "Features";

        /// <summary>All configured flags. Public through <c>GET api/features</c>, so never put secret values here.</summary>
        public static Dictionary<string, bool> GetFeatureFlags(this IConfiguration configuration) =>
            configuration.GetSection(SectionName).Get<Dictionary<string, bool>>() ?? [];

        /// <summary>Whether the flag is on in the current environment.</summary>
        public static bool IsFeatureEnabled(this IConfiguration configuration, string feature) =>
            configuration.GetValue<bool>($"{SectionName}:{feature}");
    }
}
