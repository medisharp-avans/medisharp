namespace Server.Utils
{
    public class ConvertDateTimeTo
    {
        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        public static DateTime DutchTime(DateTime dateTime)
        {
            var utcDateTime = DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);

            return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, DutchTimeZone);
        }

        public static DateTime UtcTime(DateTime dateTime)
        {
            var dutchDateTime = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);

            return TimeZoneInfo.ConvertTimeToUtc(dutchDateTime, DutchTimeZone);
        }
    }
}