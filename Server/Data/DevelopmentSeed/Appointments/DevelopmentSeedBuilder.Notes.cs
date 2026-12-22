namespace Server.Data.DevelopmentSeed;

// Notes of the specialist on appointments.
internal sealed partial class DevelopmentSeedBuilder
{
    private static readonly string[] NoteTexts =
    [
        "Patiënt voelt zich beter, klachten nemen af.",
        "Aanvullend onderzoek aangevraagd, uitslag volgt.",
        "Medicatie aangepast, controle over twee weken.",
        "Uitleg gegeven over leefstijladvies.",
        "Geen bijzonderheden gevonden bij onderzoek."
    ];


    /// <summary>Notes on completed appointments.</summary>
    private void AddNotes()
    {
        var completed = _appointments.Where(a => a.Status == AppointmentStatus.Voltooid).ToList();

        // Notes of the specialist on completed appointments, half of them visible to the GP.
        for (var i = 0; i < completed.Count; i += 3)
        {
            var appointment = completed[i];
            appointment.Notes.Add(new Note
            {
                Text = Pick(NoteTexts, i),
                IsVisibleToGp = i % 2 == 0,
                CreatedAt = appointment.EndTime.AddMinutes(10),
                LastModifiedAt = i % 4 == 0 ? appointment.EndTime.AddDays(1) : null
            });
        }
    }
}
