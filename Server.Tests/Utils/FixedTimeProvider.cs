namespace Server.Tests.Utils
{
    /// <summary>
    /// A clock that always returns the same moment, so tests that depend on "now"
    /// (for example the 24-hour cancellation rule) give the same result on every run.
    /// </summary>
    public sealed class FixedTimeProvider : TimeProvider
    {
        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private readonly DateTimeOffset _utcNow;

        private FixedTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

        /// <summary>A clock that is fixed on this moment in Dutch local time.</summary>
        public static FixedTimeProvider AtDutchTime(DateTime dutchLocalTime)
        {
            var utc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(dutchLocalTime, DateTimeKind.Unspecified), DutchTimeZone);
            return new FixedTimeProvider(new DateTimeOffset(utc, TimeSpan.Zero));
        }

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
