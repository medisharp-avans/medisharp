using Server.Models;
using Server.Models.Enums;
using System.Text.Json;

namespace Server.Data.SeedData
{
    /// <summary>Reads the versioned catalogue embedded in the application for EF Core model-managed data.</summary>
    internal class TreatmentSeedData
    {
        /// <summary>Loads deterministic reference data so migrations track additions, corrections and removals.</summary>
        public static TreatmentCode[] Read()
        {
            using var stream = typeof(TreatmentSeedData).Assembly
                .GetManifestResourceStream("Server.Data.SeedData.treatments.json")
                ?? throw new InvalidOperationException("The embedded treatment catalogue is missing.");

            var catalogue = JsonSerializer.Deserialize<CatalogueRow[]>(stream)
                ?? throw new InvalidOperationException("The embedded treatment catalogue is empty.");
            return catalogue.Select(row => new TreatmentCode
            {
                Code = row.Code, Description = row.Description, Specialism = Enum.Parse<Specialism>(row.Specialty),
                DurationInQuarters = row.DurationInQuarters, Cost = row.CostEuro
            }).ToArray();
        }

        private record CatalogueRow(string Code, string Description, string Specialty, int DurationInQuarters, decimal CostEuro);
    }
}
