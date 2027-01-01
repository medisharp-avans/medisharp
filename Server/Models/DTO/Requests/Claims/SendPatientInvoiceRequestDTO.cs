using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Claims;

/// <summary>The recipient address reviewed by the administration.</summary>
public sealed record SendPatientInvoiceRequestDTO(
    [Required, StringLength(254), EmailAddress] string RecipientEmail);
