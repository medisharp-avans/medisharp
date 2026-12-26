using Microsoft.AspNetCore.Identity;

namespace Server.Data.DevelopmentSeed;

// Users: GPs, specialists, administration employees and patients (login: dev-{name}@example.test).
internal sealed partial class DevelopmentSeedBuilder
{
    // ===== People =====

    private sealed record PatientSpec(
        int Number, string FirstName, string? Prefix, string LastName, bool HasAccount, int GpIndex, string? PolicyNumber,
        string? Bsn = null, string? PhoneNumber = null);

    // Patients 1 to 3 keep the name, BSN and policy they always had. 12 is locked out and 13 is deactivated (BEH tests).
    private static readonly PatientSpec[] PatientSpecs =
    [
        new(1, "Emma", null, "Testpersoon", true, 0, "DEV-POLIS-0001", DevelopmentDataSeeder.EmmaTestBsn, "0612345678"),
        new(2, "Daan", null, "Testpersoon", true, 0, null, DevelopmentDataSeeder.DaanTestBsn, "0687654321"),
        new(3, "Noor", null, "Testpersoon", false, 0, "DEV-POLIS-0001", DevelopmentDataSeeder.NoorTestBsn, "0611223344"),
        new(4, "Lotte", "van der", "Berg", true, 0, "DEV-POLIS-0004"),
        new(5, "Sem", null, "Hoekstra", true, 0, "DEV-POLIS-0005"),
        new(6, "Fleur", "de", "Wit", true, 1, "DEV-POLIS-0006"),
        new(7, "Milan", null, "Kuipers", true, 1, "DEV-POLIS-0007"),
        new(8, "Sophie", "van den", "Heuvel", true, 0, "DEV-POLIS-0008"),
        new(9, "Jesse", null, "Postma", true, 1, "DEV-POLIS-0009"),
        // The fake insurer rejects every policy number with "ONGELDIG" in it.
        new(10, "Eva", null, "Brouwer", true, 0, "DEV-ONGELDIG-0010"),
        new(11, "Thijs", "ter", "Haar", true, 1, null),
        new(12, "Anouk", null, "Visscher", true, 0, "DEV-POLIS-0012"),
        new(13, "Niels", null, "Dijkstra", true, 1, "DEV-POLIS-0013"),
        new(14, "Ilse", null, "Meijer", false, 0, "DEV-POLIS-0014"),
        new(15, "Joost", "van", "Leeuwen", false, 1, null),
        new(16, "Femke", null, "Willems", false, 0, "DEV-POLIS-0016"),
        new(17, "Ruben", null, "Peters", false, 1, "DEV-POLIS-0017")
    ];

    private static readonly string[] ExtraFirstNames =
        ["Noah", "Julia", "Luuk", "Tess", "Bram", "Nina", "Finn", "Maud", "Gijs", "Lena", "Daniël", "Roos", "Stijn", "Iris", "Teun", "Zoë"];

    private static readonly (string? Prefix, string LastName)[] ExtraLastNames =
        [(null, "Jacobs"), ("van", "Dijk"), (null, "Smeets"), ("de", "Jong"), (null, "Mol"), ("van der", "Meer"), (null, "Hofman"), ("van", "Vliet"), (null, "Kok"), ("den", "Hartog"), (null, "Bosman")];

    /// <summary>
    /// Patients 19 to 60: mostly with an account (log in as dev-patient-19@example.test and so on), every 7th without one
    /// and every 9th without policy number. Number 18 is the emergency registration.
    /// </summary>
    private static IEnumerable<PatientSpec> ExtraPatientSpecs()
    {
        for (var number = 19; number <= 60; number++)
        {
            var (prefix, lastName) = ExtraLastNames[number % ExtraLastNames.Length];
            yield return new PatientSpec(number, ExtraFirstNames[number % ExtraFirstNames.Length], prefix, lastName,
                HasAccount: number % 7 != 0, GpIndex: number % 2, PolicyNumber: number % 9 == 0 ? null : $"DEV-POLIS-{number:D4}");
        }
    }

    private void AddPeople()
    {
        _gps.Add(NewGeneralPractitioner("huisarts", "Dr.", null, "Visser", "Huisartsenpraktijk De Linde", "12345678"));
        _gps.Add(NewGeneralPractitioner("huisarts-2", "Dr.", "de", "Groot", "Gezondheidscentrum Noord", "87654321"));

        // Specialist 1 and 2 keep their specialism. Specialist 8 is the emergency specialist (AFS-05).
        AddSpecialist("specialist-1", "Jansen", null, Specialism.Cardiologie);
        AddSpecialist("specialist-2", "Bakker", null, Specialism.Dermatologie);
        AddSpecialist("specialist-3", "Smit", null, Specialism.Longgeneeskunde);
        AddSpecialist("specialist-4", "Mulder", null, Specialism.Oogheelkunde);
        AddSpecialist("specialist-5", "Vries", "de", Specialism.KNO);
        AddSpecialist("specialist-6", "Bos", null, Specialism.Orthopedie);
        AddSpecialist("specialist-7", "Hendriks", null, Specialism.Chirurgie);
        AddSpecialist("specialist-8", "Dekker", null, Specialism.Algemeen, isEmergencySpecialist: true);

        // The administration employees review claims and send batches (DEC-01).
        foreach (var (key, firstName) in new[] { ("administratie", "Anna"), ("administratie-2", "Mark") })
        {
            var user = NewUser(key, UserRole.Administratiemedewerker, firstName, null, "Administratie");
            var employee = new AdministrationEmployee { User = user };
            db.AdministrationEmployee.Add(employee);
            _employees.Add(employee);
        }

        _hospitalStaffUser = NewUser("medewerker", UserRole.Ziekenhuismedewerker, "Sanne", null, "Medewerker");
        _adminUser = NewUser("systeembeheerder", UserRole.Systeembeheerder, "Bram", null, "Beheerder");
        db.Users.AddRange(_hospitalStaffUser, _adminUser);

        foreach (var spec in PatientSpecs.Concat(ExtraPatientSpecs()))
            _patients.Add(NewPatient(spec));

        // Registered in an emergency, without referral, GP or policy (AFS-05).
        var emergencyPatient = new Patient
        {
            IsTemporaryPatient = true,
            IsEmergencyRegistration = true,
            Bsn = NextBsn(),
            FirstName = "Onbekend",
            LastName = "Spoedpatiënt",
            Email = Email("patient-18"),
            PostalCode = "1260ZZ",
            HouseNumber = "18"
        };
        db.Patients.Add(emergencyPatient);
        _patients.Add(emergencyPatient);

        // Account states for the user management tests (BEH).
        var lockedUser = _patients[11].User!;
        lockedUser.IsLockedOut = true;
        lockedUser.FailedLoginAttempts = 5;
        _patients[12].User!.DeactivatedAt = _now.AddDays(-20);
    }

    private User NewUser(string key, UserRole role, string firstName, string? prefix, string lastName, string? phoneNumber = null) =>
        new()
        {
            FirstName = firstName,
            NamePrefix = prefix,
            LastName = lastName,
            Email = Email(key),
            PhoneNumber = phoneNumber,
            // One hash for everybody: hashing 30 passwords one by one would delay every start by seconds.
            PasswordHash = PasswordHash,
            Role = role,
            CreatedAt = _now.AddDays(-90)
        };

    private static string Email(string key) =>
        $"{DevelopmentDataSeeder.UserEmailPrefix}{key}{DevelopmentDataSeeder.UserEmailDomain}";

    private GeneralPractitioner NewGeneralPractitioner(string key, string firstName, string? prefix, string lastName, string practice, string agbCode)
    {
        var user = NewUser(key, UserRole.Huisarts, firstName, prefix, lastName);
        var gp = new GeneralPractitioner { User = user, PracticeName = practice, AgbCode = agbCode, Email = user.Email };
        db.GeneralPractitioners.Add(gp);
        return gp;
    }

    private void AddSpecialist(string key, string lastName, string? prefix, Specialism specialism, bool isEmergencySpecialist = false)
    {
        var specialist = new Specialist
        {
            User = NewUser(key, UserRole.Specialist, "Dr.", prefix, lastName),
            Specialism = specialism,
            IsEmergencySpecialist = isEmergencySpecialist
        };
        db.Specialists.Add(specialist);
        _specialists.Add(specialist);
        _specialistBySpecialism[specialism] = specialist;
        _busy[specialist] = [];
    }

    private Patient NewPatient(PatientSpec spec)
    {
        var gp = _gps[spec.GpIndex];
        var patient = new Patient
        {
            Bsn = spec.Bsn ?? NextBsn(),
            PhoneNumber = spec.PhoneNumber ?? $"06{_random.Next(10000000, 99999999)}",
            PostalCode = $"{_random.Next(1000, 9999)}{(char)('A' + _random.Next(26))}{(char)('A' + _random.Next(26))}",
            HouseNumber = spec.Number.ToString(),
            DateOfBirth = DateOnly.FromDateTime(Today.AddYears(-_random.Next(8, 85)).AddDays(-_random.Next(0, 365))),
            GeneralPractitioner = gp,
            EncryptedPolicyNumber = spec.PolicyNumber is null ? null : encryption.Encrypt(spec.PolicyNumber, PatientPolicyNumberPurpose)
        };

        if (spec.HasAccount)
        {
            patient.User = NewUser($"patient-{spec.Number}", UserRole.Patient, spec.FirstName, spec.Prefix, spec.LastName, patient.PhoneNumber);
            patient.Email = patient.User.Email;
        }
        else
        {
            // Registered through a referral, so without account. The name lives on the patient itself.
            patient.IsTemporaryPatient = true;
            patient.FirstName = spec.FirstName;
            patient.NamePrefix = spec.Prefix;
            patient.LastName = spec.LastName;
            patient.Email = Email($"patient-{spec.Number}");
        }

        if (spec.PolicyNumber is not null) _policyNumbers[patient] = spec.PolicyNumber;
        db.Patients.Add(patient);
        return patient;
    }

    /// <summary>A BSN that passes the 11-test, in the 99999xxxx range that RvIG reserves for tests.</summary>
    private string NextBsn()
    {
        while (true)
        {
            var first8 = $"99999{_random.Next(0, 1000):D3}";
            var sum = 0;
            for (var i = 0; i < 8; i++)
                sum += (first8[i] - '0') * (9 - i);

            var check = sum % 11;
            if (check == 10)
                continue;

            var bsn = first8 + check;
            if (_usedBsns.Add(bsn))
                return bsn;
        }
    }
}
