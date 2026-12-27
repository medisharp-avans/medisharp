using System.Text.Json.Serialization;

namespace Server.Models.DTO.Responses.Claims;

/// <summary>Information the administration uses to review a patient invoice.</summary>
public sealed record InvoiceOverviewDTO(
    int Id,
    string PatientName,
    string? RecipientEmail,
    [property: JsonConverter(typeof(JsonStringEnumConverter<InvoiceReason>))] InvoiceReason Reason,
    [property: JsonConverter(typeof(JsonStringEnumConverter<InvoiceStatus>))] InvoiceStatus Status,
    decimal Amount,
    string? InvoiceNumber,
    bool HasPaymentPlan);
