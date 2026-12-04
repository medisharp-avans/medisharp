namespace Server.Services
{
    /// <summary>
    /// The times at which appointments can be planned: Monday to Friday from 09:00 to 17:00, starting on a quarter of an hour.
    /// These are the same rules the automatic planning of AFS-07 uses (PlanningService); rescheduling (AFS-04b) follows them too.
    /// </summary>
    public static class WorkingHours
    {
        public static readonly TimeSpan DayStart = TimeSpan.FromHours(9);
        public static readonly TimeSpan DayEnd = TimeSpan.FromHours(17);
        public static readonly TimeSpan Step = TimeSpan.FromMinutes(15);

        /// <summary>True on Monday to Friday.</summary>
        public static bool IsWorkday(DateTime day) =>
            day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

        /// <summary>
        /// True when an appointment from <paramref name="start"/> with this <paramref name="duration"/> fits within one workday
        /// and starts on a quarter of an hour.
        /// </summary>
        public static bool IsBookable(DateTime start, TimeSpan duration) =>
            IsWorkday(start)
            && start.TimeOfDay >= DayStart
            && start.TimeOfDay + duration <= DayEnd
            && start.Ticks % Step.Ticks == 0;

        /// <summary>All start times of one day that fit an appointment of this duration, in steps of 15 minutes.</summary>
        public static IEnumerable<DateTime> StartTimes(DateTime day, TimeSpan duration)
        {
            if (!IsWorkday(day)) yield break;

            for (var start = day.Date + DayStart; start + duration <= day.Date + DayEnd; start += Step)
                yield return start;
        }
    }
}
