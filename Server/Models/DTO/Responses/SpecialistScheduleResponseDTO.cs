namespace Server.Models.DTO.Responses
{
    public sealed record SpecialistScheduleResponseDTO(
        DateTimeOffset StartTime,
        DateTimeOffset EndTime);
}