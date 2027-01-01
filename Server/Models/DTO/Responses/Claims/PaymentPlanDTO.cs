namespace Server.Models.DTO.Responses.Claims;

/// <summary>The arrangement stored with a patient invoice.</summary>
public sealed record PaymentPlanDTO(int NumberOfInstallments, decimal InstallmentAmount, DateOnly StartDate, string? Terms);
