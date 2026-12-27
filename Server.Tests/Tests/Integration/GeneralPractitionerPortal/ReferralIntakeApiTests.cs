using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.GeneralPractitionerPortal;

[TestClass]
[TestCategory("Integration")]
public class ReferralIntakeApiTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private const string CreateUrl = "/api/referrals";
    private const string OpenUrl = "/api/referrals/open";
    private const string LookupUrl = "/api/referrals/patient-lookup";
    private const string SpecialistsUrl = "/api/referrals/specialists";
    private const string UploadUrl = "/api/referrals/with-attachments";

    [TestMethod]
    public async Task ValidRequestSavesOnlySelectedDataAndPlansAnAppointment()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        var request = AfsHelper.Valid() with { PatientPhoneNumber = " ", PatientPostalCode = " 1234ab " };

        using var result = await gp.PostAsJsonAsync(CreateUrl, request);
        Assert.AreEqual(HttpStatusCode.Created, result.StatusCode);
        using var reply = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
        // The GP does not get the appointment time back (data minimisation).
        CollectionAssert.AreEquivalent(new[] { "id", "status", "createdAtUtc" },
            reply.RootElement.EnumerateObject().Select(field => field.Name).ToArray());

        var stored = await DbContext.Referrals.Include(r => r.Patient).SingleAsync(r => r.Patient.Bsn == request.Bsn);
        Assert.AreEqual(ReferralStatus.Ingepland, stored.Status);
        Assert.AreEqual(1, stored.GeneralPractitionerId);
        Assert.IsNull(stored.PreferredSpecialistId);
        Assert.AreEqual(request.ReasonForReferral, stored.Reason);
        Assert.AreEqual(request.MedicalInformation, stored.MedicalInformation);
        Assert.AreEqual(request.Medication, stored.Medication);
        Assert.IsFalse(await DbContext.Allergies.AnyAsync(a => a.PatientId == stored.PatientId));
        Assert.AreEqual("1234AB", stored.Patient.PostalCode);
        Assert.AreEqual(request.PatientEmailAddress, stored.Patient.Email);
        Assert.AreEqual(request.PatientLastName, stored.Patient.LastName);
        Assert.IsNull(stored.Patient.UserId);
        Assert.IsTrue(stored.Patient.IsTemporaryPatient);
        Assert.IsNull(stored.Patient.PhoneNumber);

        // AFS-03: the appointment is planned automatically, from tomorrow, on a weekday between 09:00 and 17:00.
        var appointment = await DbContext.Appointments.Include(a => a.Specialist)
            .SingleAsync(a => a.ReferralId == stored.Id);
        var tomorrow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam")).Date.AddDays(1);
        Assert.AreEqual(stored.PatientId, appointment.PatientId);
        Assert.AreEqual(Specialism.KNO, appointment.Specialist.Specialism);
        Assert.AreEqual(AppointmentStatus.Ingepland, appointment.Status);
        var start = Server.Utils.ConvertDateTimeTo.DutchTime(appointment.StartTime);
        var end = Server.Utils.ConvertDateTimeTo.DutchTime(appointment.EndTime);
        Assert.IsTrue(start >= tomorrow);
        Assert.IsFalse(start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        Assert.IsTrue(start.TimeOfDay >= TimeSpan.FromHours(9));
        Assert.IsTrue(end <= start.Date.AddHours(17));
        Assert.AreEqual("Ingepland", reply.RootElement.GetProperty("status").GetString());

        using var administration = api.CreateClient(UserRole.Ziekenhuismedewerker);
        var overview = await administration.GetFromJsonAsync<AppointmentOverviewItemDTO[]>("/api/appointments");
        var row = overview!.Single(a => a.Id == appointment.Id);
        Assert.AreEqual($"{request.PatientFirstName} {request.PatientNamePrefix} {request.PatientLastName}", row.PatientName);
        Assert.IsTrue(row.CanCancel);
        Assert.IsTrue(row.CanReschedule);
    }

    [TestMethod]
    public async Task CreateReferral_SavesPreferredSpecialistSelectedByGp()
    {
        var preferredSpecialistId = await DbContext.Specialists
            .Where(specialist => specialist.Specialism == Specialism.KNO)
            .OrderBy(specialist => specialist.Id)
            .Select(specialist => specialist.Id)
            .FirstAsync();
        await using var api = await ReferralTestApi.StartAsync(autoSchedulingEnabled: false);
        using var gp = api.CreateClient(UserRole.Huisarts);
        var request = JsonSerializer.SerializeToNode(AfsHelper.Valid(), JsonSerializerOptions.Web)!
            .AsObject();
        request["preferredSpecialistId"] = preferredSpecialistId;

        using var result = await gp.PostAsJsonAsync(CreateUrl, request);

        Assert.AreEqual(HttpStatusCode.Created, result.StatusCode, await result.Content.ReadAsStringAsync());
        var reply = await result.Content.ReadFromJsonAsync<CreatedReferralDTO>();
        Assert.IsNotNull(reply);
        var stored = await DbContext.Referrals.AsNoTracking().SingleAsync(referral => referral.Id == reply.Id);
        Assert.AreEqual(preferredSpecialistId, stored.PreferredSpecialistId);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "Voorkeursspecialist van een ander specialisme")]
    [DataRow(false, DisplayName = "Onbekende voorkeursspecialist")]
    public async Task CreateReferral_RejectsInvalidPreferredSpecialist(bool specialistExists)
    {
        var preferredSpecialistId = specialistExists
            ? await DbContext.Specialists.Where(specialist => specialist.Specialism == Specialism.Cardiologie)
                .Select(specialist => specialist.Id).SingleAsync()
            : int.MaxValue;
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        var request = AfsHelper.Valid() with { PreferredSpecialistId = preferredSpecialistId };

        using var result = await gp.PostAsJsonAsync(CreateUrl, request);

        Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
        var problem = await result.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.IsNotNull(problem);
        Assert.IsTrue(problem.Errors.ContainsKey("preferredSpecialistId"));
        Assert.IsFalse(await DbContext.Patients.AnyAsync(patient => patient.Bsn == request.Bsn));
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    public async Task GpCanListOnlySpecialistsFromTheRequestedSpecialism()
    {
        var expectedIds = await DbContext.Specialists.Where(specialist => specialist.Specialism == Specialism.KNO)
            .OrderBy(specialist => specialist.Id).Select(specialist => specialist.Id).ToArrayAsync();
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);

        var choices = await gp.GetFromJsonAsync<SpecialistOptionDTO[]>(SpecialistsUrl + "?specialism=KNO");

        Assert.IsNotNull(choices);
        Assert.IsNotEmpty(choices);
        CollectionAssert.AreEqual(expectedIds, choices.Select(specialist => specialist.Id).ToArray());
        Assert.IsTrue(choices.All(specialist => !string.IsNullOrWhiteSpace(specialist.Name)));

        var empty = await gp.GetFromJsonAsync<SpecialistOptionDTO[]>(SpecialistsUrl + "?specialism=Oogheelkunde");
        Assert.IsNotNull(empty);
        Assert.IsEmpty(empty);
        using var invalid = await gp.GetAsync(SpecialistsUrl + "?specialism=Onbekend");
        using var missing = await gp.GetAsync(SpecialistsUrl);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [TestMethod]
    public async Task ReferralStaysOpenWhenNoSpecialistHasAFreeSlot()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);

        // The test data has no Oogheelkunde specialist, so the planner cannot find a slot.
        using var result = await gp.PostAsJsonAsync(CreateUrl,
            AfsHelper.Valid() with { Specialism = "Oogheelkunde", TreatmentCode = "Z0004" });

        Assert.AreEqual(HttpStatusCode.Created, result.StatusCode);
        var reply = await result.Content.ReadFromJsonAsync<CreatedReferralDTO>();
        Assert.AreEqual("Open", reply!.Status);
        var stored = await DbContext.Referrals.SingleAsync(r => r.Id == reply.Id);
        Assert.AreEqual(ReferralStatus.Open, stored.Status);
        Assert.IsFalse(await DbContext.Appointments.AnyAsync(a => a.ReferralId == stored.Id));
    }

    [TestMethod]
    public async Task EmergencyUrgencyIsNotAcceptedInGpIntake()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var result = await gp.PostAsJsonAsync(CreateUrl,
            AfsHelper.Valid() with { Urgency = ReferralUrgency.Spoed });

        Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
        StringAssert.Contains(await result.Content.ReadAsStringAsync(), "Kies een geldige urgentie");
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    [DataRow("bsn", "Vul het BSN in")]
    [DataRow("specialism", "Kies een specialisme")]
    [DataRow("treatmentCode", "Kies een behandelcode")]
    [DataRow("patientFirstName", "Vul de voornaam in")]
    [DataRow("patientPostalCode", "Vul de postcode in")]
    public async Task MissingNullEmptyAndWhitespaceFieldsDoNotSave(string field, string message)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        var json = JsonSerializer.SerializeToNode(AfsHelper.Valid(), JsonSerializerOptions.Web)!.AsObject();
        json.Remove(field);
        await VerifyBadRequestAsync(gp, json, message);
        foreach (var value in new[] { null, "", " " })
        {
            json[field] = value;
            await VerifyBadRequestAsync(gp, json, message);
        }
        Assert.IsFalse(await DbContext.Patients.AnyAsync(p => p.Bsn == AfsHelper.Bsn));
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    [DataRow("1234")]
    [DataRow("01234567A")]
    public async Task InvalidBsnIsRejected(string bsn)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var result = await gp.PostAsJsonAsync(CreateUrl, AfsHelper.Valid() with { Bsn = bsn });
        Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
        StringAssert.Contains(await result.Content.ReadAsStringAsync(), "Vul een BSN van 9 cijfers in");
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    [DataRow("t")]
    [DataRow("1234 ABC")]
    public async Task InvalidPostalCodeIsRejected(string postalCode)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var result = await gp.PostAsJsonAsync(CreateUrl, AfsHelper.Valid() with
        {
            PatientPostalCode = postalCode
        });
        Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    [DataRow("dossier")]
    [DataRow("status")]
    [DataRow("appointmentId")]
    [DataRow("storageKey")]
    [DataRow("attachments")]
    public async Task ExtraFieldsAreRejectedWithoutEchoingTheirContents(string field)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        const string marker = "NIET-MEESTUREN-AFS-01a";
        var json = JsonSerializer.SerializeToNode(AfsHelper.Valid(), JsonSerializerOptions.Web)!.AsObject();
        json[field] = marker;
        using var result = await gp.PostAsJsonAsync(CreateUrl, json);
        Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.DoesNotContain(marker, await result.Content.ReadAsStringAsync());
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    public async Task UnexpectedStorageErrorIsReportedWithoutPatientValues()
    {
        const string sensitiveMarker = "FICTIEVE GEVOELIGE WAARDE";
        var blockedPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-{sensitiveMarker}");
        try
        {
            // A file at the configured directory path makes staging fail without changing the database.
            await File.WriteAllTextAsync(blockedPath, "Fictief testbestand");
            using var log = new TestLog.CapturedApiLog();
            await using var api = await ReferralTestApi.StartAsync(attachmentPath: blockedPath, logger: log);
            using var gp = api.CreateClient(UserRole.Huisarts);
            using var form = AfsHelper.Upload("test.pdf", AfsHelper.FileBytes("pdf"));
            using var reply = await gp.PostAsync(UploadUrl, form);
            Assert.AreEqual(HttpStatusCode.InternalServerError, reply.StatusCode);
            Assert.DoesNotContain(sensitiveMarker, await reply.Content.ReadAsStringAsync());
            Assert.IsFalse(log.Messages.Any(message => message.Contains(sensitiveMarker, StringComparison.Ordinal)));
            Assert.IsTrue(log.Messages.Any(message => message.Contains("TraceId", StringComparison.Ordinal)));
            Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
        }
        finally
        {
            File.Delete(blockedPath);
        }
    }

    [TestMethod]
    [DataRow("Development", null, HttpStatusCode.Unauthorized)]
    [DataRow("Development", UserRole.Patient, HttpStatusCode.Forbidden)]
    [DataRow("Development", UserRole.Ziekenhuismedewerker, HttpStatusCode.Forbidden)]
    [DataRow("Production", UserRole.Patient, HttpStatusCode.Forbidden)]
    [DataRow("Staging", null, HttpStatusCode.Unauthorized)]
    public async Task CreateLookupUploadAndSpecialistOptionsRequireTheGpRole(
        string environment, UserRole? role, HttpStatusCode expected)
    {
        await using var api = await ReferralTestApi.StartAsync(environment);
        using var client = api.CreateClient(role);
        using var create = await client.PostAsJsonAsync(CreateUrl, AfsHelper.Valid());
        using var lookup = await client.PostAsJsonAsync(LookupUrl, new { query = "Dalen" });
        using var form = AfsHelper.Upload("test.pdf", AfsHelper.FileBytes("pdf"));
        using var upload = await client.PostAsync(UploadUrl, form);
        using var specialists = await client.GetAsync(SpecialistsUrl + "?specialism=KNO");
        Assert.AreEqual(expected, create.StatusCode);
        Assert.AreEqual(expected, lookup.StatusCode);
        Assert.AreEqual(expected, upload.StatusCode);
        Assert.AreEqual(expected, specialists.StatusCode);
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    [TestMethod]
    public async Task GpsSeeOnlyTheirOwnOpenReferralsHospitalStaffCanSeeAll()
    {
        var other = new GeneralPractitioner
        {
            User = new User { FirstName = "Dr.", LastName = "Testarts", Email = "other-gp@example.test", Role = UserRole.Huisarts }
        };
        DbContext.GeneralPractitioners.Add(other);
        await DbContext.SaveChangesAsync();

        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts, other.UserId);
        using var originalGp = api.CreateClient(UserRole.Huisarts);
        using var staff = api.CreateClient(UserRole.Ziekenhuismedewerker);
        using var patient = api.CreateClient(UserRole.Patient);
        using var anonymous = api.CreateClient();
        // No Oogheelkunde specialist exists, so this referral cannot be planned and stays in the open queue.
        using var created = await gp.PostAsJsonAsync(CreateUrl,
            AfsHelper.Valid() with { Specialism = "Oogheelkunde", TreatmentCode = "Z0004" });
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        using var gpReply = await gp.GetAsync(OpenUrl);
        Assert.IsTrue(gpReply.Headers.CacheControl?.NoStore == true);
        var own = await gpReply.Content.ReadFromJsonAsync<PagedResult<ReferralListItemDTO>>();
        Assert.IsNotNull(own);
        Assert.AreEqual(AfsHelper.Bsn, own.Items.Single().Bsn);
        Assert.AreEqual(1, own.TotalCount);
        var otherRows = await originalGp.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl);
        Assert.IsNotNull(otherRows);
        Assert.HasCount(2, otherRows.Items);
        Assert.IsTrue(otherRows.Items.All(row => row.Bsn != AfsHelper.Bsn));
        var all = await staff.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl);
        Assert.IsNotNull(all);
        Assert.HasCount(3, all.Items);
        Assert.AreEqual(3, all.TotalCount);

        // Search, sort and the urgency filter work on top of the role rule
        var searched = await staff.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl + "?search=" + AfsHelper.Bsn);
        var searchedBySpecialism = await staff.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl + "?search=oogheel");
        var sortedByBsn = await staff.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl + "?sortBy=Bsn&sortDescending=true");
        var firstPage = await staff.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl + "?pageSize=2");
        var spoedOnly = await staff.GetFromJsonAsync<PagedResult<ReferralListItemDTO>>(OpenUrl + "?urgency=Spoed");
        Assert.AreEqual(AfsHelper.Bsn, searched!.Items.Single().Bsn);
        Assert.AreEqual("Oogheelkunde", searchedBySpecialism!.Items.Single().Specialism.ToString());
        CollectionAssert.AreEqual(
            all.Items.Select(row => row.Bsn).OrderByDescending(bsn => bsn, StringComparer.Ordinal).ToList(),
            sortedByBsn!.Items.Select(row => row.Bsn).ToList());
        Assert.HasCount(2, firstPage!.Items);
        Assert.AreEqual(2, firstPage.TotalPages);
        Assert.IsTrue(spoedOnly!.Items.All(row => row.Urgency == "Spoed"));
        using var denied = await patient.GetAsync(OpenUrl);
        using var notLoggedIn = await anonymous.GetAsync(OpenUrl);
        using var invalidPage = await staff.GetAsync(OpenUrl + "?page=0");
        Assert.AreEqual(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, notLoggedIn.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidPage.StatusCode);
    }

    [TestMethod]
    public async Task LookupCanPrefillAnExistingPatientAndRejectsAnInvalidSearch()
    {
        var existing = await DbContext.Patients.Include(patient => patient.User)
            .SingleAsync(patient => patient.Bsn == "111222333");
        existing.Email = "vorig@example.test";
        existing.User!.Email = "actueel@example.test";
        await DbContext.SaveChangesAsync();

        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var unknown = await gp.PostAsJsonAsync(LookupUrl, new { query = "OnbekendeTestnaam" });
        Assert.AreEqual(HttpStatusCode.OK, unknown.StatusCode);
        var noMatches = (await unknown.Content.ReadFromJsonAsync<ReferralPatientSearchDTO>())!;
        Assert.IsEmpty(noMatches.Patients);
        Assert.IsFalse(noMatches.HasMore);
        using var invalid = await gp.PostAsJsonAsync(LookupUrl, new { query = " " });
        using var byBsn = await gp.PostAsJsonAsync(LookupUrl, new { bsn = "111222333" });
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, byBsn.StatusCode);

        using var known = await gp.PostAsJsonAsync(LookupUrl, new { query = " Jan  Jans " });
        Assert.AreEqual(HttpStatusCode.OK, known.StatusCode);
        Assert.IsTrue(known.Headers.CacheControl?.NoStore == true);
        var previous = (await known.Content.ReadFromJsonAsync<ReferralPatientSearchDTO>())!.Patients.Single();
        Assert.AreEqual("Jan", previous.PatientFirstName);
        Assert.AreEqual("Jansen", previous.PatientLastName);
        Assert.AreEqual("111222333", previous.Bsn);
        Assert.AreEqual("actueel@example.test", previous.PatientEmailAddress);

        var submitted = AfsHelper.Valid() with
        {
            Bsn = previous.Bsn, PatientFirstName = previous.PatientFirstName, PatientNamePrefix = null,
            PatientLastName = previous.PatientLastName, PatientEmailAddress = previous.PatientEmailAddress,
            PatientPhoneNumber = previous.PatientPhoneNumber
        };
        using var outdated = await gp.PostAsJsonAsync(CreateUrl,
            submitted with { PatientEmailAddress = "vorig@example.test" });
        Assert.AreEqual(HttpStatusCode.Conflict, outdated.StatusCode);
        using var created = await gp.PostAsJsonAsync(CreateUrl, submitted);
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        Assert.AreEqual(1, (await DbContext.Referrals.SingleAsync(r => r.Id > 2)).PatientId);
        Assert.AreEqual(3, await DbContext.Patients.CountAsync());
    }

    [TestMethod]
    public async Task LookupLimitsAlphabeticalMatchesAndSupportsFirstNamesAndPrefixes()
    {
        var gpId = await DbContext.GeneralPractitioners.Select(gp => gp.Id).SingleAsync();
        var names = new[]
        {
            ("Noor", "Testwal"), ("Mila", "Testberg"), ("Sam", "Testakker"),
            ("Evi", "Testbos"), ("Adam", "Testberg"), ("Daan", "Testveld"),
            ("Bas", "Testzoom")
        };
        DbContext.Patients.AddRange(names.Select((name, index) => new Patient
        {
            Bsn = $"10000{index:D4}", FirstName = name.Item1, LastName = name.Item2,
            NamePrefix = name.Item1 == "Mila" ? "van" : null, GeneralPractitionerId = gpId, IsTemporaryPatient = true
        }));
        await DbContext.SaveChangesAsync();
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);

        using var response = await gp.PostAsJsonAsync(LookupUrl, new { query = "Test" });
        response.EnsureSuccessStatusCode();
        var result = (await response.Content.ReadFromJsonAsync<ReferralPatientSearchDTO>())!;
        Assert.IsTrue(result.HasMore);
        CollectionAssert.AreEqual(new[] { "Sam", "Adam", "Mila", "Evi", "Daan" },
            result.Patients.Select(patient => patient.PatientFirstName).ToArray());

        foreach (var query in new[] { "Mil", "van Testber", "Mila Testber", "Mila van Test" })
        {
            using var narrowed = await gp.PostAsJsonAsync(LookupUrl, new { query });
            narrowed.EnsureSuccessStatusCode();
            var match = (await narrowed.Content.ReadFromJsonAsync<ReferralPatientSearchDTO>())!;
            Assert.AreEqual("Mila", match.Patients.Single().PatientFirstName);
            Assert.IsFalse(match.HasMore);
        }
    }

    [TestMethod]
    public async Task PatientSearchOnlyReturnsPatientsAssignedToTheSignedInGp()
    {
        var firstGp = await DbContext.GeneralPractitioners.SingleAsync();
        var secondGp = new GeneralPractitioner
        {
            User = new User
            {
                FirstName = "Fictieve", LastName = "Testarts", Email = "tweede-huisarts@example.test", Role = UserRole.Huisarts
            }
        };
        DbContext.Patients.AddRange(
            new Patient { Bsn = "100000001", FirstName = "Eva", LastName = "Testveld", GeneralPractitioner = firstGp, IsTemporaryPatient = true },
            new Patient { Bsn = "100000002", FirstName = "Noor", LastName = "Testveld", GeneralPractitioner = secondGp, IsTemporaryPatient = true },
            new Patient { Bsn = "100000003", FirstName = "Sam", LastName = "Testveld", IsTemporaryPatient = true });
        await DbContext.SaveChangesAsync();

        await using var api = await ReferralTestApi.StartAsync();
        using var first = api.CreateClient(UserRole.Huisarts, firstGp.UserId);
        using var second = api.CreateClient(UserRole.Huisarts, secondGp.UserId);

        using var firstResponse = await first.PostAsJsonAsync(LookupUrl, new { query = "Testv" });
        using var secondResponse = await second.PostAsJsonAsync(LookupUrl, new { query = "Testv" });
        firstResponse.EnsureSuccessStatusCode();
        secondResponse.EnsureSuccessStatusCode();
        var firstResult = (await firstResponse.Content.ReadFromJsonAsync<ReferralPatientSearchDTO>())!;
        var secondResult = (await secondResponse.Content.ReadFromJsonAsync<ReferralPatientSearchDTO>())!;
        Assert.AreEqual("100000001", firstResult.Patients.Single().Bsn);
        Assert.AreEqual("100000002", secondResult.Patients.Single().Bsn);
        Assert.IsFalse(firstResult.HasMore);
        Assert.IsFalse(secondResult.HasMore);
    }

    [TestMethod]
    [DataRow("name")]
    [DataRow("prefix")]
    [DataRow("postcode")]
    [DataRow("house number")]
    [DataRow("email")]
    [DataRow("phone")]
    public async Task SameBsnWithDifferentDetailsDoesNotSave(string field)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        var original = AfsHelper.Valid();
        using var first = await gp.PostAsJsonAsync(CreateUrl, original);
        Assert.AreEqual(HttpStatusCode.Created, first.StatusCode);
        var conflicting = field switch
        {
            "name" => original with { PatientLastName = "AndereTestnaam" },
            "prefix" => original with { PatientNamePrefix = null },
            "postcode" => original with { PatientPostalCode = "5678 CD" },
            "house number" => original with { PatientHouseNumber = "34" },
            "email" => original with { PatientEmailAddress = "other@example.test" },
            _ => original with { PatientPhoneNumber = "0000000001" },
        };
        using var second = await gp.PostAsJsonAsync(CreateUrl, conflicting);
        Assert.AreEqual(HttpStatusCode.Conflict, second.StatusCode);
        Assert.DoesNotContain(original.Bsn!, await second.Content.ReadAsStringAsync());
        var patient = await DbContext.Patients.SingleAsync(p => p.Bsn == original.Bsn);
        Assert.AreEqual(original.PatientLastName, patient.LastName);
        Assert.AreEqual(original.PatientPostalCode!.Replace(" ", ""), patient.PostalCode);
        Assert.AreEqual(original.PatientHouseNumber, patient.HouseNumber);
        Assert.AreEqual(original.PatientEmailAddress, patient.Email);
        Assert.AreEqual(original.PatientPhoneNumber, patient.PhoneNumber);
        Assert.AreEqual(1, await DbContext.Referrals.CountAsync(r => r.PatientId == patient.Id));
    }

    [TestMethod]
    public async Task MatchingPatientCanReceiveAnotherReferral()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        var original = AfsHelper.Valid();
        using var first = await gp.PostAsJsonAsync(CreateUrl, original);
        using var second = await gp.PostAsJsonAsync(CreateUrl, original with
        {
            PatientPostalCode = "1234ab", PatientHouseNumber = "12 a", PatientPhoneNumber = null
        });
        Assert.AreEqual(HttpStatusCode.Created, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.Created, second.StatusCode);
        var patient = await DbContext.Patients.SingleAsync(p => p.Bsn == original.Bsn);
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync(r => r.PatientId == patient.Id));
    }

    [TestMethod]
    public async Task RegisteredPatientWithoutAccountIsVisibleInAuthorizedPlanning()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var created = await gp.PostAsJsonAsync(CreateUrl, AfsHelper.Valid());
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        var id = await DbContext.Patients.Where(patient => patient.Bsn == AfsHelper.Bsn)
            .Select(patient => patient.Id).SingleAsync();

        const string searchUrl = "/api/planning/search/patients";
        using var anonymous = api.CreateClient();
        using var patient = api.CreateClient(UserRole.Patient);
        using var specialist = api.CreateClient(UserRole.Specialist);
        using var unauthenticated = await anonymous.GetAsync(searchUrl);
        using var forbidden = await patient.GetAsync(searchUrl);
        Assert.AreEqual(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var results = await specialist.GetFromJsonAsync<PlanningResponseDTO[]>(searchUrl);
        Assert.IsNotNull(results);
        Assert.AreEqual("Sam van Dalen", results.Single(result => result.patientId == id).patientFullName);
    }

    [TestMethod]
    public async Task CatalogueAndMedicalOptionsComeFromTheSharedDatabase()
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var anonymous = api.CreateClient();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var specialist = api.CreateClient(UserRole.Specialist);
        const string specialismsUrl = "/api/treatments/specialties";
        const string treatmentsUrl = "/api/treatments?specialism=KNO";
        foreach (var url in new[] { specialismsUrl, treatmentsUrl })
        {
            using var unauthorized = await anonymous.GetAsync(url);
            using var forbidden = await specialist.GetAsync(url);
            Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
            Assert.AreEqual(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        var specialisms = await gp.GetFromJsonAsync<string[]>(specialismsUrl);
        Assert.IsNotNull(specialisms);
        Assert.Contains("KNO", specialisms);
        var catalogue = await gp.GetFromJsonAsync<TreatmentCodeDTO[]>(treatmentsUrl);
        Assert.IsNotNull(catalogue);
        Assert.IsTrue(catalogue.Any(item => item.Code == "Z0005"));
        Assert.IsTrue(catalogue.Any(item => item.Code == "KNO002"));
        var options = await gp.GetFromJsonAsync<ReferralOptionsDTO>("/api/referrals/options");
        Assert.IsNotNull(options);
        Assert.Contains("Paracetamol", options.Medication);
        Assert.Contains("Pinda", options.Allergies);
        Assert.DoesNotContain("Onbekend", options.Allergies);
    }

    [TestMethod]
    [DataRow("Z9999", "KNO")]
    [DataRow("Z0001", "KNO")]
    public async Task InvalidTreatmentDoesNotSave(string code, string specialism)
    {
        await using var api = await ReferralTestApi.StartAsync();
        using var gp = api.CreateClient(UserRole.Huisarts);
        using var result = await gp.PostAsJsonAsync(CreateUrl, AfsHelper.Valid() with
        {
            TreatmentCode = code, Specialism = specialism
        });
        Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.AreEqual(2, await DbContext.Referrals.CountAsync());
    }

    private static async Task VerifyBadRequestAsync(HttpClient client, JsonObject request, string message)
    {
        using var reply = await client.PostAsJsonAsync(CreateUrl, request);
        Assert.AreEqual(HttpStatusCode.BadRequest, reply.StatusCode);
        StringAssert.Contains(await reply.Content.ReadAsStringAsync(), message);
    }
}
