using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.SpecialistPortal
{
    public class CreateResearchResultsRequestDTO
    {
        [Required(ErrorMessage = "Patiënt is verplicht.")]
        [Range(1, int.MaxValue, ErrorMessage = "Kies een geldige patiënt.")]
        public int PatientId { get; set; }

        [Required(ErrorMessage = "Status is verplicht.")]
        [EnumDataType(typeof(ResearchResultStatus), ErrorMessage = "Ongeldige status voor onderzoeksresultaat.")]
        public ResearchResultStatus Status { get; set; } = ResearchResultStatus.Concept;

        [Required(ErrorMessage = "Onderzoekstype is verplicht.")]
        [StringLength(50, MinimumLength = 1, ErrorMessage = "Onderzoekstype mag maximaal 50 tekens lang zijn.")]
        public string Type { get; set; } = string.Empty;

        [StringLength(100, ErrorMessage = "Waarde mag maximaal 100 tekens lang zijn.")]
        public string? Value { get; set; }

        [StringLength(200, ErrorMessage = "Toelichting mag maximaal 200 tekens lang zijn.")]
        public string? Note { get; set; }

        [MaxLength(5, ErrorMessage = "Je kunt maximaal 5 bijlagen toevoegen.")]
        public IReadOnlyList<IFormFile> Attachments { get; set; } = [];
    }
}