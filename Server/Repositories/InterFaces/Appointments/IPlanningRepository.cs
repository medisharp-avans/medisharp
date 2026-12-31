
namespace Server.Repositories.Interfaces.Appointments
{
    /// <summary>
    /// Defines data access operations for appointment scheduling, specialist lookups, and availability checks.
    /// </summary>
    public interface IPlanningRepository : IRepository<Patient>
    {
        /// <summary>
        /// Retrieves all patients and maps their information to planning response data transfer objects.
        /// </summary>
        /// <returns>A list of <see cref="PlanningResponseDTO"/> representing all patients.</returns>
        Task<List<PlanningResponseDTO>> GetAllPatientsAsync();

        /// <summary>
        /// Retrieves active treatment codes associated with a specific medical specialism.
        /// </summary>
        /// <param name="spec">The name or code of the specialism.</param>
        /// <returns>A list of matching active <see cref="TreatmentCode"/> entities. Returns an empty list if the specialism is invalid.</returns>
        Task<List<TreatmentCode>> GetCodesBySpecialism(string spec);

        /// <summary>
        /// Retrieves specialists associated with a specific medical specialism and maps their information to planning response data transfer objects.
        /// </summary>
        /// <param name="spec">The name or code of the specialism.</param>
        /// <returns>A list of <see cref="PlanningResponseDTO"/> representing the specialists. Returns an empty list if the specialism is invalid.</returns>
        Task<List<PlanningResponseDTO>> GetSpecialistsBySpecialism(string spec);

        /// <summary>Gets specialist IDs and display names for a selected specialism.</summary>
        Task<IReadOnlyList<SpecialistOptionDTO>> GetSpecialistOptionsAsync(
            Specialism specialism, CancellationToken cancellationToken);

        /// <summary>Gets the specialists and their calendar connection data for automatic referral scheduling.</summary>
        Task<IReadOnlyList<Specialist>> GetSpecialistsForReferralAsync(
            Specialism specialism, CancellationToken cancellationToken);

        /// <summary>
        /// Checks whether the specified specialist has any non-cancelled appointments or external calendar events that overlap with the given time range.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist.</param>
        /// <param name="start">The start time of the range to check.</param>
        /// <param name="end">The end time of the range to check.</param>
        /// <returns><c>true</c> if an overlapping busy interval exists; otherwise, <c>false</c>.</returns>
        Task<bool> HasOverlapAsync(int specialistId, DateTime start, DateTime end);

        /// <summary>
        /// Retrieves all busy time intervals for a specialist within the specified search window.
        /// Combines internal appointments and synced external calendar events, converting external events to Dutch local time.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist.</param>
        /// <param name="windowStart">The start of the search window in Dutch local time.</param>
        /// <param name="windowEnd">The end of the search window in Dutch local time.</param>
        /// <returns>A list of <c>(Start, End)</c> tuples in Dutch local time representing unavailable intervals.</returns>
        Task<List<(DateTime Start, DateTime End)>> GetBusyIntervalsAsync(int specialistId, DateTime windowStart, DateTime windowEnd);

        /// <summary>
        /// Same as <see cref="GetBusyIntervalsAsync"/>, but without one appointment: the appointment that is being rescheduled (AFS-04b),
        /// which may overlap its own current time.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist.</param>
        /// <param name="excludedAppointmentId">The id of the appointment that does not count as busy.</param>
        /// <param name="windowStart">The start of the search window in Dutch local time.</param>
        /// <param name="windowEnd">The end of the search window in Dutch local time.</param>
        /// <returns>A list of <c>(Start, End)</c> tuples in Dutch local time representing unavailable intervals.</returns>
        Task<List<(DateTime Start, DateTime End)>> GetBusyIntervalsExceptAsync(int specialistId, int excludedAppointmentId, DateTime windowStart, DateTime windowEnd);

        /// <summary>
        /// Retrieves the specialist associated with the specified user.
        /// </summary>
        /// <param name="userId">The unique identifier of the user.</param>
        /// <returns>The matching <see cref="Specialist"/>, or <c>null</c> if no specialist is associated with the user.</returns>
        Task<Specialist?> GetSpecialistAsync(int userId);

        /// <summary>
        /// Checks whether a specialist with the specified ID exists.
        /// </summary>
        /// <param name="specialistId">The unique identifier of the specialist.</param>
        /// <returns><c>true</c> if the specialist exists; otherwise, <c>false</c>.</returns>
        Task<bool> SpecialistExistsAsync(int specialistId);
    }
}
