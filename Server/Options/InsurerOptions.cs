using System.ComponentModel.DataAnnotations;

namespace Server.Configuration
{
    /// <summary>
    /// Settings of the insurer claims API (Zorgverzekeraar Declaratie API) from the "Insurer" configuration section.
    /// </summary>
    public class InsurerOptions
    {
        public const string SectionName = "Insurer";

        /// <summary>Base URL of the API, for example https://api.zorgverzekeraar.nl/v1/.</summary>
        [Required]
        [Url]
        public string BaseUrl { get; set; } = string.Empty;

        /// <summary>
        /// True uses <c>FakeInsurerClient</c> instead of the real HTTP client. The real insurer API does not exist
        /// for this project, so this is on in every environment until there is one to connect to.
        /// </summary>
        public bool UseFake { get; set; } = true;

        /// <summary>How often the background worker sends the submitted claim lines that have no answer yet.</summary>
        [Range(5, 86400)]
        public int PollIntervalSeconds { get; set; } = 30;

        /// <summary>Timeout of one request to the insurer.</summary>
        [Range(1, 300)]
        public int TimeoutSeconds { get; set; } = 10;
    }
}
