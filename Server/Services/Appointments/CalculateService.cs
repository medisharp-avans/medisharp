
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services.Appointments
{
    public class CalculateService(ITreatmentCodeRepository repository) : ICalculateService
    {
        /// <inheritdoc />
        public async Task<DateTime> CalculateAppointmentEndTime(
            DateTime startTime,
            string treatmentCode)
        {
            var code = await repository.GetByCodeAsync(treatmentCode);

            if (code == null)
            {
                throw new KeyNotFoundException(
                    $"Zorgcode {treatmentCode} bestaat niet.");
            }

            var durationInMinutes = code.DurationInQuarters * 15;

            DateTime endTime = startTime.AddMinutes(durationInMinutes);

            return endTime;
        }
    }
}
