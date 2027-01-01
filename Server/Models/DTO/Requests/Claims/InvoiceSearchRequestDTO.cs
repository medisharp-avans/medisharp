using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Server.Models.DTO.Requests.Claims;

/// <summary>Filters the invoice overview before paging. Patient names are sent in the request body.</summary>
public sealed class InvoiceSearchRequestDTO : PagedQuery
{
    public bool Sent { get; set; }

    [EnumDataType(typeof(InvoiceStatus))]
    [JsonConverter(typeof(JsonStringEnumConverter<InvoiceStatus>))]
    public InvoiceStatus? Status { get; set; }
}
