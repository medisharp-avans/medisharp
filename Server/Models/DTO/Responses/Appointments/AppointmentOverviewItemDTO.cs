namespace Server.Models.DTO.Responses.Appointments
{
    /// <summary>
    /// One row of the appointments overview (GET /api/appointments), for patients, specialists and hospital employees.
    /// Init properties instead of a constructor, so EF Core can project to it in the query.
    /// The Can… flags are filled in by the service, because they depend on the role and the current time.
    /// </summary>
    public record AppointmentOverviewItemDTO
    {
        public int Id { get; init; }
        public DateTime StartTime { get; init; }
        public DateTime EndTime { get; init; }

        /// <summary>The name of the AppointmentStatus, for example "Ingepland" or "TeLaatGeannuleerd".</summary>
        public string Status { get; init; } = string.Empty;

        public string PatientName { get; init; } = string.Empty;
        public string SpecialistName { get; init; } = string.Empty;
        public string Specialism { get; init; } = string.Empty;

        /// <summary>Address of the hospital, the same one as in the appointment emails.</summary>
        public string Location { get; init; } = string.Empty;

        /// <summary>True when the caller may cancel this appointment now (planned and not started yet).</summary>
        public bool CanCancel { get; init; }

        /// <summary>True when the caller may move this appointment to another time slot (AFS-04b).</summary>
        public bool CanReschedule { get; init; }

        /// <summary>True when cancelling now costs the patient money: a patient within 24 hours (AC-AFS-04a_5).</summary>
        public bool CancellationIsLate { get; init; }
    }
}
