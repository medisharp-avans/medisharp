using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Claims;

/// <summary>Installment arrangement entered by the hospital administration.</summary>
public sealed class SavePaymentPlanRequestDTO
{
    [Range(1, short.MaxValue, ErrorMessage = "Vul een geldig aantal termijnen in.")]
    public int NumberOfInstallments { get; init; }

    [Range(typeof(decimal), "0.01", "99999999.99", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true, ErrorMessage = "Vul een geldig termijnbedrag in.")]
    public decimal InstallmentAmount { get; init; }

    [Required(ErrorMessage = "Vul de startdatum in.")]
    public DateOnly? StartDate { get; init; }

    [StringLength(500, ErrorMessage = "De voorwaarden mogen maximaal 500 tekens bevatten.")]
    public string? Terms { get; init; }
}
