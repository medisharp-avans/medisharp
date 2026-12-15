using System.ComponentModel.DataAnnotations;

namespace Server.Configuration
{
    public class RateLimitOptions
    {
        public const string SectionName = "RateLimit";

        public const string LoginPolicy = "login";

        public bool Enabled { get; set; } = true;

        [Range(1, 1000)]
        public int PermitLimit { get; set; } = 5;

        [Range(1, 3600)]
        public int WindowSeconds { get; set; } = 60;
    }
}
