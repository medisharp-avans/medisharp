using Server.Models.Enums;

namespace Server.Models.DTO.Responses
{
    public record ResearchResultOverviewResponseDTO
    {
        public int Id { get; init; }
        public ResearchResultStatus Status { get; init; }
        public string Type { get; init; } = string.Empty;
        public string? Value { get; init; } = string.Empty;
        public string? Note { get; init; } = string.Empty;
        public DateTime? ReleasedAt { get; init; }
        public string EnteredByName { get; init; } = string.Empty;
        public IReadOnlyList<ResearchResultAttachmentResponseDTO> Attachments { get; init; } = [];
        public ResearchResultPatientResponseDTO? Patient { get; set; }
    }

    public record ResearchResultAttachmentResponseDTO
    {
        public Guid Id { get; init; }
        public string FileName { get; init; } = string.Empty;
        public string ContentType { get; init; } = string.Empty;
        public long SizeInBytes { get; init; }
        public DateTime UploadedAt { get; init; }
    }

    public class ResearchResultPatientResponseDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Bsn { get; set; }
        public string? Email { get; set; }
    }
}
