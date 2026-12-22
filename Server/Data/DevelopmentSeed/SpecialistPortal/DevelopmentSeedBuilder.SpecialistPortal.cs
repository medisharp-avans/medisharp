namespace Server.Data.DevelopmentSeed;

// Prescriptions and consultation requests of specialists.
internal sealed partial class DevelopmentSeedBuilder
{
    /// <summary>Prescriptions on completed appointments.</summary>
    private void AddPrescriptions()
    {
        var completed = _appointments.Where(a => a.Status == AppointmentStatus.Voltooid).ToList();

        // Prescriptions of the specialist, some finished and some without end date.
        if (_medications.Count > 0)
        {
            for (var i = 0; i < completed.Count; i += 2)
            {
                var appointment = completed[i];
                var start = DateOnly.FromDateTime(appointment.StartTime);
                db.Prescriptions.Add(new Prescription
                {
                    Patient = appointment.Patient,
                    Specialist = appointment.Specialist,
                    Medication = Pick(_medications, i),
                    Dosage = "1 stuk",
                    Frequency = i % 4 == 0 ? "1 keer per dag" : "3 keer per dag",
                    NumberOfDoses = 14 + 7 * (i % 4),
                    StartDate = start,
                    EndDate = i % 3 == 0 ? null : start.AddDays(14),
                    Instructions = i % 2 == 0 ? "Innemen met een glas water." : null,
                    CreatedAt = appointment.EndTime
                });
            }
        }
    }

    /// <summary>Requests of one specialist to another one (ZKH-04): waiting, accepted, answered and declined.</summary>
    private void AddConsultationRequests()
    {
        ConsultationRequestStatus[] statuses = Enum.GetValues<ConsultationRequestStatus>();
        for (var i = 0; i < 10; i++)
        {
            var requester = _specialists[i % _specialists.Count];
            var recipient = _specialists[(i + 2) % _specialists.Count];
            var status = statuses[i % statuses.Length];
            db.ConsultationRequests.Add(new ConsultationRequest
            {
                Patient = _patients[(i * 2) % (_patients.Count - 1)],
                Requester = requester,
                RequestedSpecialism = recipient.Specialism,
                // A request that nobody picked up yet is not assigned to a specialist.
                Recipient = status == ConsultationRequestStatus.Requested ? null : recipient,
                Status = status,
                Question = $"Graag uw mening over de klachten van deze patiënt (ontwikkeldata, vraag {i + 1}).",
                CreatedAt = _now.AddDays(-i * 2)
            });
        }
    }
}
