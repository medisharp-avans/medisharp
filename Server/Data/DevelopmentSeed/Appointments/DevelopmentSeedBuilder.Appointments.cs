namespace Server.Data.DevelopmentSeed;

// Appointments (AFS): planned, completed, cancelled and cancelled too late, with their notes.
internal sealed partial class DevelopmentSeedBuilder
{
    /// <summary>
    /// Appointments without referral: follow-ups that were planned by hand, by the specialist or at the desk.
    /// </summary>
    private void AddStandaloneAppointments(List<Patient> patients)
    {
        var codes = PlannableCodes.ToList();

        for (var pi = 0; pi < patients.Count; pi++)
        {
            var patient = patients[pi];

            // Completed appointments in the past, 3 to ~100 days ago: the basis for claims and invoices.
            for (var k = 0; k < 7 + pi % 4; k++)
            {
                var code = codes[(pi + k * 4) % codes.Count];
                NewAppointment(patient, _specialistBySpecialism[code.Specialism], code,
                    Today.AddDays(-(3 + k * 11 + _random.Next(0, 7))), AppointmentStatus.Voltooid);
            }

            // Planned in the future.
            for (var k = 0; k < 1 + pi % 2; k++)
            {
                var code = codes[(pi * 2 + k) % codes.Count];
                NewAppointment(patient, _specialistBySpecialism[code.Specialism], code,
                    Today.AddDays(2 + k * 9 + _random.Next(0, 6)), AppointmentStatus.Ingepland);
            }
        }

        // Cancelled in time (AC-AFS-04a_1: the time slot is free again), by the patient or by the specialist, past and future.
        for (var k = 0; k < 10; k++)
        {
            var patient = patients[(k * 3) % patients.Count];
            var code = codes[(k * 2) % codes.Count];
            var specialist = _specialistBySpecialism[code.Specialism];
            var day = k % 2 == 0 ? Today.AddDays(3 + k) : Today.AddDays(-(5 + k * 6));
            var appointment = NewAppointment(patient, specialist, code, day, AppointmentStatus.Geannuleerd);
            appointment.CancelledBy = k % 3 == 0 ? specialist.User : patient.User ?? patient.GeneralPractitioner!.User;
            appointment.CancelledAt = appointment.StartTime.AddDays(-2 - k % 3);
        }

        // Cancelled less than 24 hours before the start (AC-AFS-04a_5): invoiced to the patient (DEC-04). Only patients with an account cancel.
        var withAccount = patients.Where(p => p.User is not null).ToList();
        for (var k = 0; k < 8; k++)
        {
            var patient = withAccount[(k * 2 + 1) % withAccount.Count];
            var code = codes[(k * 3 + 1) % codes.Count];
            var appointment = NewAppointment(patient, _specialistBySpecialism[code.Specialism], code,
                Today.AddDays(-(4 + k * 9)), AppointmentStatus.TeLaatGeannuleerd);
            appointment.IsLateCancellation = true;
            appointment.CancelledBy = patient.User;
            appointment.CancelledAt = appointment.StartTime.AddHours(-2 - k % 5);
        }

        // The emergency patient was seen by the emergency specialist without a referral (AFS-05).
        var emergencyPatient = _patients.Single(p => p.IsEmergencyRegistration);
        var emergencySpecialist = _specialists.Single(s => s.IsEmergencySpecialist);
        var emergencyAppointment = NewAppointment(emergencyPatient, emergencySpecialist, _codes["GENERAL"],
            Today.AddDays(-3), AppointmentStatus.Voltooid, type: "Spoed");
        emergencyAppointment.IsAutoScheduled = false;
    }

    /// <summary>
    /// Creates an appointment on the given day in a free time slot of the specialist (no overlap, workdays 08:00 to 17:00).
    /// The end time follows from the duration of the treatment code (in quarters of an hour).
    /// </summary>
    private Appointment NewAppointment(
        Patient patient, Specialist specialist, TreatmentCode code, DateTime day, AppointmentStatus status,
        Referral? referral = null, int startHour = -1, string? type = null)
    {
        var minutes = code.DurationInQuarters * 15;
        var start = FindFreeSlot(specialist, day, minutes, startHour);
        _busy[specialist].Add((start, start.AddMinutes(minutes)));

        var appointment = new Appointment
        {
            Patient = patient,
            Specialist = specialist,
            Referral = referral,
            TreatmentCode = code.Code,
            TreatmentCodeDetails = code,
            Type = type ?? _appointmentTypes.GetValueOrDefault(code.Code, "Consult"),
            StartTime = start,
            EndTime = start.AddMinutes(minutes),
            Status = status,
            // The system plans appointments of a referral on its own (AFS-01); follow-ups are planned by hand.
            IsAutoScheduled = referral is not null && status == AppointmentStatus.Ingepland
        };
        db.Appointments.Add(appointment);
        _appointments.Add(appointment);
        return appointment;
    }

    /// <summary>The first free start on the day (or the nearest workday) from the wanted hour on, in steps of 15 minutes.</summary>
    private DateTime FindFreeSlot(Specialist specialist, DateTime day, int minutes, int startHour)
    {
        // Past days move back to a weekday, future days move forward.
        var step = day.Date < Today ? -1 : 1;
        day = day.Date;
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            day = day.AddDays(step);

        var start = day.AddHours(startHour >= 0 ? startHour : 8 + _random.Next(0, 8)).AddMinutes(startHour >= 0 ? 0 : 15 * _random.Next(0, 4));
        while (true)
        {
            var end = start.AddMinutes(minutes);
            if (end.TimeOfDay > TimeSpan.FromHours(17))
            {
                day = day.AddDays(step);
                while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    day = day.AddDays(step);
                start = day.AddHours(8);
                continue;
            }

            if (!_busy[specialist].Any(b => start < b.End && end > b.Start))
                return start;

            start = start.AddMinutes(15);
        }
    }

    /// <summary>The date (00:00) of the n-th workday from today, skipping Saturdays and Sundays.</summary>
    private DateTime NextWorkday(int workdaysAhead)
    {
        var date = Today;
        while (workdaysAhead > 0)
        {
            date = date.AddDays(1);
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                workdaysAhead--;
        }
        return date;
    }
}
