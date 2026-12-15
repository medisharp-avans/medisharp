using Server.Models.Enums;

namespace Server.Models.DTO.Responses
{
    public class PlanningResponseDTO
    {
        public int? patientId { get; set; }
        public string? patientFullName { get; set; }

        // Patient details the planner can search on (feedback AFS-03): everything stored about the patient.
        public string? Bsn { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Address { get; set; }
        public string? PostalCode { get; set; }
        public string? HouseNumber { get; set; }
        public string? City { get; set; }

        public int? SpecialistId { get; set; }
        public string? SpecialistFullName { get; set; }
        public string? Specialism { get; set; }
    }
}
