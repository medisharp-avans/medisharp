using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Server.Models.Enums;

namespace Server.Models.DTO.Requests.SpecialistPortal
{
    public class UpdateResearchResultRequestDTO
    {
        [EnumDataType(typeof(ResearchResultStatus), ErrorMessage = "Ongeldige status voor onderzoeksresultaat.")]
        public ResearchResultStatus? Status { get; set; }

        [StringLength(50, MinimumLength = 1, ErrorMessage = "Onderzoekstype mag maximaal 50 tekens lang zijn.")]
        public string? Type { get; set; }

        [StringLength(100, ErrorMessage = "Waarde mag maximaal 100 tekens lang zijn.")]
        public string? Value { get; set; }

        [StringLength(200, ErrorMessage = "Toelichting mag maximaal 200 tekens lang zijn.")]
        public string? Note { get; set; }

        public List<Guid> RemoveAttachmentIds { get; set; } = [];

        [MaxLength(5, ErrorMessage = "Je kunt maximaal 5 nieuwe bijlagen tegelijk toevoegen.")]
        public IReadOnlyList<IFormFile> NewAttachments { get; set; } = [];
    }
}