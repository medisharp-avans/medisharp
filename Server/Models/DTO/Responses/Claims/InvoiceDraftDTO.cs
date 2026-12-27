using System.Text.Json.Serialization;

namespace Server.Models.DTO.Responses.Claims;

/// <summary>Information the administration reviews before confirming an invoice.</summary>
public sealed record InvoiceDraftDTO(
    int Id,
    string PatientName,
    string? RecipientEmail,
    [property: JsonConverter(typeof(JsonStringEnumConverter<InvoiceReason>))] InvoiceReason Reason,
    [property: JsonConverter(typeof(JsonStringEnumConverter<InvoiceStatus>))] InvoiceStatus Status,
    decimal Amount);
