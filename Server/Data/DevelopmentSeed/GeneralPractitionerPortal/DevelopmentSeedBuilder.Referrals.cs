namespace Server.Data.DevelopmentSeed;

// Treatment codes and referrals (HUI).
internal sealed partial class DevelopmentSeedBuilder
{
    // ===== Treatment codes =====

    private sealed record CodeSpec(string Name, string Description, Specialism Specialism, int Quarters, decimal Cost, string AppointmentType);

    private void AddTreatmentCodes()
    {
        // The first three codes are the original ones. The surgery costs more than the fake insurer's maximum of 1000 euro,
        // so it gets "maximum bereikt". The old code is inactive. Codes of radiology and psychiatry have no specialist,
        // so referrals for them stay open with nobody to plan them.
        CodeSpec[] specs =
        [
            new("CONSULT", "Standaard eerste consult (ontwikkeldata)", Specialism.Cardiologie, 4, 75.00m, "Consult"),
            new("FOLLOWUP", "Vervolgconsult (ontwikkeldata)", Specialism.Cardiologie, 2, 45.00m, "Controle"),
            new("CHECK", "Controleafspraak (ontwikkeldata)", Specialism.KNO, 2, 35.00m, "Controle"),
            new("SKIN", "Huidonderzoek (ontwikkeldata)", Specialism.Dermatologie, 3, 60.00m, "Consult"),
            new("LUNG", "Longfunctieonderzoek (ontwikkeldata)", Specialism.Longgeneeskunde, 3, 90.00m, "Onderzoek"),
            new("EYE", "Oogmeting (ontwikkeldata)", Specialism.Oogheelkunde, 2, 55.00m, "Onderzoek"),
            new("ENT", "Gehooronderzoek (ontwikkeldata)", Specialism.KNO, 3, 65.00m, "Onderzoek"),
            new("ORTHO", "Knieconsult (ontwikkeldata)", Specialism.Orthopedie, 4, 110.00m, "Consult"),
            new("SURGERY", "Kleine operatie (ontwikkeldata)", Specialism.Chirurgie, 6, 1250.00m, "Operatie"),
            new("GENERAL", "Algemeen consult (ontwikkeldata)", Specialism.Algemeen, 2, 50.00m, "Consult"),
            new("XRAY", "Röntgenfoto (ontwikkeldata)", Specialism.Radiologie, 1, 40.00m, "Onderzoek"),
            new("PSYCH", "Intakegesprek (ontwikkeldata)", Specialism.Psychiatrie, 4, 130.00m, "Consult")
        ];

        foreach (var spec in specs)
        {
            var code = new TreatmentCode
            {
                Code = $"{DevelopmentDataSeeder.TreatmentCodePrefix}{spec.Name}",
                Description = spec.Description,
                Specialism = spec.Specialism,
                DurationInQuarters = spec.Quarters,
                Cost = spec.Cost,
                IsActive = true
            };
            _codes[spec.Name] = code;
            _appointmentTypes[code.Code] = spec.AppointmentType;
            db.TreatmentCodes.Add(code);
        }

        db.TreatmentCodes.Add(new TreatmentCode
        {
            Code = $"{DevelopmentDataSeeder.TreatmentCodePrefix}OLD",
            Description = "Vervallen consult, niet meer te kiezen (ontwikkeldata)",
            Specialism = Specialism.Algemeen,
            DurationInQuarters = 2,
            Cost = 30.00m,
            IsActive = false
        });
    }

    private readonly Dictionary<string, string> _appointmentTypes = [];

    /// <summary>Treatment codes that a specialist can handle, for appointments that are planned or completed.</summary>
    private IEnumerable<TreatmentCode> PlannableCodes =>
        _codes.Values.Where(c => _specialistBySpecialism.ContainsKey(c.Specialism) && c.Specialism != Specialism.Algemeen);


    private static readonly Dictionary<Specialism, string[]> Reasons = new()
    {
        [Specialism.Cardiologie] = ["Pijn op de borst bij inspanning.", "Hartkloppingen sinds enkele weken.", "Verhoogde bloeddruk die niet daalt met medicatie."],
        [Specialism.Dermatologie] = ["Verdachte moedervlek die van kleur verandert.", "Chronisch eczeem dat niet reageert op zalf.", "Acne met littekenvorming."],
        [Specialism.Longgeneeskunde] = ["Hardnekkige hoest langer dan drie maanden.", "Benauwdheid bij lichte inspanning.", "Vermoeden van astma."],
        [Specialism.Oogheelkunde] = ["Wazig zien aan het rechteroog.", "Plotselinge lichtflitsen.", "Controle na oogverwonding."],
        [Specialism.KNO] = ["Terugkerende oorontsteking.", "Gehoorverlies links.", "Aanhoudende keelpijn en heesheid."],
        [Specialism.Orthopedie] = ["Knieklachten na een val.", "Schouderpijn bij het heffen van de arm.", "Pijn in de heup bij lopen."],
        [Specialism.Chirurgie] = ["Liesbreuk met toenemende pijn.", "Zwelling in de nek.", "Verwijdering van een lipoom."],
        [Specialism.Radiologie] = ["Röntgenfoto van de pols na een val.", "Echo van de buik wegens pijn rechtsboven."],
        [Specialism.Psychiatrie] = ["Aanhoudende somberheid en slaapproblemen.", "Paniekaanvallen die toenemen."]
    };

    private static readonly string[] ClinicalQuestions =
    [
        "Graag uw beoordeling en advies.",
        "Is aanvullend onderzoek nodig?",
        "Graag onderzoek en behandeling indien nodig.",
        "Klachten bestaan enkele weken, geen verbetering met zelfzorg."
    ];

    private void AddReferralsAndAppointments()
    {
        var accountPatients = _patients.Where(p => !p.IsEmergencyRegistration).ToList();
        var consult = _codes["CONSULT"];
        var skin = _codes["SKIN"];
        var check = _codes["CHECK"];

        // The three original demo referrals come first, so they keep the ids 1 to 3:
        // #1 is planned for the next workday at 09:00, #2 is open and can be planned in the UI,
        // #3 is open for the patient without account.
        var referral1 = NewReferral(_patients[0], consult, _specialistBySpecialism[Specialism.Cardiologie], ReferralStatus.Ingepland,
            ReferralUrgency.Regulier, daysAgo: 2, "Testverwijzing wegens aanhoudende klachten.", "Ontwikkeldata: klachten bestaan enkele weken.");
        NewAppointment(_patients[0], _specialistBySpecialism[Specialism.Cardiologie], consult, NextWorkday(1), AppointmentStatus.Ingepland,
            referral1, startHour: 9);
        NewReferral(_patients[1], skin, _specialistBySpecialism[Specialism.Dermatologie], ReferralStatus.Open,
            ReferralUrgency.Regulier, daysAgo: 1, "Testverwijzing voor een controle.", "Ontwikkeldata: periodieke controle.");
        NewReferral(_patients[2], check, null, ReferralStatus.Open,
            ReferralUrgency.Regulier, daysAgo: 0, "Testverwijzing voor een patiënt zonder account.", "Ontwikkeldata: klachten sinds een week.");

        // More referrals in every state: 30 open, 27 planned and 50 completed, in random order.
        List<ReferralStatus> statuses =
        [
            .. Enumerable.Repeat(ReferralStatus.Open, 30),
            .. Enumerable.Repeat(ReferralStatus.Ingepland, 27),
            .. Enumerable.Repeat(ReferralStatus.Afgerond, 50)
        ];
        Shuffle(statuses);
        var codes = _codes.Values.ToList();

        for (var i = 0; i < statuses.Count; i++)
        {
            var status = statuses[i];
            var patient = accountPatients[i % accountPatients.Count];
            var code = codes[(i * 5) % codes.Count];
            var hasSpecialist = _specialistBySpecialism.TryGetValue(code.Specialism, out var specialist);
            var urgency = i % 10 == 0 ? ReferralUrgency.Spoed : i % 5 == 0 ? ReferralUrgency.Urgent : ReferralUrgency.Regulier;
            var reason = Pick(Reasons.GetValueOrDefault(code.Specialism, ["Controle van eerdere klachten."]), i);
            var question = Pick(ClinicalQuestions, i);

            // Without specialist (radiology, psychiatry) a referral can only stay open.
            if (!hasSpecialist)
                status = ReferralStatus.Open;

            // Open referrals: every second one names a preferred specialist, some are older than the 21-day planning target.
            var preferred = status == ReferralStatus.Open && i % 2 == 0 ? null : specialist;
            switch (status)
            {
                case ReferralStatus.Open:
                    var open = NewReferral(patient, code, preferred, status, urgency, daysAgo: i % 7 == 0 ? 25 + i % 15 : i % 20, reason, question);
                    if (hasSpecialist && i % 9 == 0)
                        open.SchedulingIssue = Referral.ExternalCalendarUnavailableIssue;
                    break;

                case ReferralStatus.Ingepland:
                    // Planned by the system (AFS-01), some days from now.
                    var planned = NewReferral(patient, code, preferred, status, urgency, daysAgo: _random.Next(1, 14), reason, question);
                    NewAppointment(patient, specialist!, code, Today.AddDays(_random.Next(1, 26)), AppointmentStatus.Ingepland, planned);
                    break;

                default:
                    // The consultation took place, 3 to 21 days after the referral. These appointments can be claimed.
                    var appointmentDay = Today.AddDays(-_random.Next(3, 110));
                    var done = NewReferral(patient, code, preferred, status, urgency,
                        daysAgo: (int)(Today - appointmentDay).TotalDays + _random.Next(3, 21), reason, question);
                    NewAppointment(patient, specialist!, code, appointmentDay, AppointmentStatus.Voltooid, done);
                    break;
            }
        }

        AddStandaloneAppointments(accountPatients);
    }

    private Referral NewReferral(
        Patient patient, TreatmentCode code, Specialist? preferredSpecialist, ReferralStatus status, ReferralUrgency urgency,
        int daysAgo, string reason, string? clinicalQuestion)
    {
        var referral = new Referral
        {
            Patient = patient,
            GeneralPractitioner = patient.GeneralPractitioner!,
            Specialism = preferredSpecialist?.Specialism ?? code.Specialism,
            PreferredSpecialist = preferredSpecialist,
            Reason = reason,
            ClinicalQuestion = clinicalQuestion,
            Urgency = urgency,
            TreatmentCode = code.Code,
            TreatmentCodeDetails = code,
            Status = status,
            CreatedAt = _now.AddDays(-daysAgo).AddMinutes(-_random.Next(0, 600)),
            Medication = _random.Next(3) == 0 ? "Paracetamol 500 mg, zo nodig" : null,
            MedicalInformation = _random.Next(4) == 0 ? "Geen bijzonderheden in de voorgeschiedenis." : null
        };
        db.Referrals.Add(referral);
        return referral;
    }
}
