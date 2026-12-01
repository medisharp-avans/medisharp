# AFS-01a - Datamodel en verwijzingen aanmaken

Dit model ondersteunt de gegevens uit AFS-01a. Het staat los van het dashboard.
AFS-01a heeft een patiëntregister voor deze workflow. De koppeling met AFS-03
wordt afgestemd wanneer de branches samenkomen.

## Vastgelegde keuzes

- `Referral` bevat een momentopname van de afgesproken patientgegevens en de
  medische informatie die de huisarts voor deze verwijzing selecteert. Het model
  bevat geen volledig huisartsendossier, afspraak of tijdslot.
- Een nieuwe verwijzing krijgt een `PatientId`. Eén patiëntrecord per BSN bevat
  voornaam, optioneel tussenvoegsel, achternaam, postcode, huisnummer, optioneel
  telefoonnummer en e-mailadres. Elke verwijzing bewaart de gegevens zoals
  opgegeven bij die aanvraag.
- De migratie bewaart eerder opgeslagen volledige namen. Zodra de huisarts bij
  een bestaande patiënt de afzonderlijke naamvelden invult en de verwijzing
  opslaat, kan die patiënt ook op achternaam worden gevonden.
- De migratie behoudt historische verwijzingen. Hun `PatientId` blijft leeg
  totdat een koppeling met bestaande patiëntgegevens kan worden vastgesteld.
- Een nieuwe verwijzing krijgt `Status = Open` en een aanmaaktijd in UTC.
  Status en aanmaaktijd zijn geen invoervelden voor het toekomstige formulier.
- Alleen de bevestigde urgentie `Regular` (weergave: `Regulier`) is opgenomen.
  Andere urgenties en vervolgstatussen moeten nog worden afgestemd.
- Specialisme en behandelcode worden voor nieuwe verwijzingen gecontroleerd tegen
  de meegeleverde behandelcatalogus. De verwijzing bewaart de bijbehorende namen
  en codes als momentopname; bestaande verwijzingen worden niet herschreven.

## Gegevens van een verwijzing

De migratie naar postcode en huisnummer bewaart adres en woonplaats van oudere
verwijzingen in de bestaande kolommen. Bij nieuwe verwijzingen worden die
kolommen leeggelaten. De nieuwe velden blijven voor oudere verwijzingen leeg
totdat de gegevens uit een betrouwbare bron beschikbaar zijn.

Tussenvoegsel, telefoonnummer en bijlagen zijn optioneel. De andere inhoudelijke velden
zijn verplicht. De maximale lengtes zijn technische ontwerpkeuzes,
geen aanvullende eisen uit het interview. Medische tekstvelden krijgen
`nvarchar(max)` om inhoud niet tot een korte omschrijving te beperken.

| Gegeven | Property | Opslag / maximale lengte |
| --- | --- | --- |
| Identificatie verwijzing | `Id` | `uniqueidentifier`, primaire sleutel |
| BSN | `Bsn` | `varchar(9)`, bewaart voorloopnullen; geen unieke sleutel |
| Voornaam, tussenvoegsel en achternaam | `PatientFirstName`, `PatientNamePrefix`, `PatientLastName` | Samen maximaal 200 tekens, met spaties |
| Volledige naam voor het overzicht | `PatientName` | 200 tekens |
| Postcode | `PatientPostalCode` | Verplicht voor nieuwe verwijzingen, maximaal 12 tekens |
| Huisnummer | `PatientHouseNumber` | Verplicht voor nieuwe verwijzingen, maximaal 20 tekens inclusief toevoeging |
| Telefoonnummer | `PatientPhoneNumber` | Optioneel, maximaal 32 tekens |
| E-mailadres | `PatientEmailAddress` | 254 tekens |
| Specialisme | `Specialty` | 100 tekens |
| Behandelcode | `TreatmentCode` | 50 tekens |
| Reden van verwijzing en vraagstelling | `ReasonForReferral` | `nvarchar(max)` |
| Losse vraagstelling uit oudere aanvragen | `ClinicalQuestion` | `nvarchar(max)`, leeg bij het nieuwe formulier |
| Medicatie | `Medication` | `nvarchar(max)` |
| Medische gegevens | `MedicalInformation` | `nvarchar(max)` |
| Allergieen | `Allergies` | `nvarchar(max)` |
| Urgentie | `Urgency` | enum, opgeslagen als tekst van maximaal 32 tekens |
| Status | `Status` | enum, opgeslagen als tekst; standaard `Open` |
| Aanmaaktijd | `CreatedAtUtc` | `datetimeoffset`, gezet bij aanmaken van het object |

De EF Core-configuratie registreert de tabellen `Referrals` en
`ReferralAttachments`. Een index op `Status` en `CreatedAtUtc` ondersteunt een
later overzicht van open verwijzingen op aanmaaktijd.

## Optionele bijlagen

Een verwijzing heeft nul of meer `ReferralAttachment`-records. Elke bijlage hoort
bij precies een verwijzing via de verplichte foreign key `ReferralId`.

| Property | Betekenis |
| --- | --- |
| `Id` | Eigen identificatie van de bijlage |
| `ReferralId` | Verwijzing waartoe de bijlage behoort |
| `FileName` | Oorspronkelijke bestandsnaam, maximaal 255 tekens |
| `ContentType` | Mediatype, maximaal 127 tekens |
| `StorageKey` | Interne sleutel voor bestandsopslag, maximaal 500 tekens |
| `SizeInBytes` | Bestandsgrootte als `long` |

Dit is uitsluitend metadata. De opslagvoorziening en uploadfunctie bestaan nog
niet. `StorageKey` moet later door de server worden toegekend en is geen door de
gebruiker aan te leveren bestandspad. De latere uploadfunctie moet afbeeldingen
en pdf's controleren, inclusief bestandstype, grootte en toegangsrechten.

Het verwijderen van een verwijzing verwijdert door de foreign key ook de
bijbehorende metadata. Het opruimen van de daadwerkelijke bestanden vereist
later aparte afhandeling in de opslagservice; er is nu geen verwijderendpoint.

## Grens met de volgende fasen

`InitialCreate` bevat inmiddels de tabellen voor verwijzingen en bijlagenmetadata.
`Program.cs` past migrations bij opstarten automatisch toe. Neem de migration en
modelsnapshot samen met het model op in de branch. De onderstaande afspraken
blijven nodig voor de verdere aansluiting op de rest van het project.

Nog af te stemmen:

1. De koppeling met het huisartsaccount en eventueel een gezamenlijke patient.
   De identiteit van de verwijzer moet straks uit de ingelogde gebruiker komen.
2. Eventuele aanvullende urgenties en de routering naar het bevoegde ziekenhuis.
   De bron voor specialismen en behandelcodes is inmiddels de aangeleverde CSV.
3. De opslagvoorziening, toegestane afbeeldingstypen en limieten voor bijlagen.

## Verwijzingen aanmaken (fase 2)

`POST /api/referrals` op de backend valideert een `CreateReferralRequest` en slaat
de verwijzing op via `IReferralIntakeService` en een EF Core-repository, beide scoped.
Bij succes volgt
HTTP 201 met uitsluitend `id`, `status` (`Open`) en `createdAtUtc`. Er is
een overzicht voor ziekenhuispersoneel. Een detailroute voor individuele
verwijzingen is toekomstig werk. Een volledig fictief voorbeeld staat in `Server/Server.http` en
kan ook via Swagger worden verstuurd.

De DTO gebruikt dezelfde validatieregels in de HTTP-pipeline en in de service.
Ontbrekende, null, lege en alleen uit witruimte bestaande verplichte velden worden
geweigerd met HTTP 400 en veldfouten onder `errors` (camelCase veldnamen).
De meldingen voor `bsn`, `specialty` en `treatmentCode` zijn respectievelijk
`Vul het BSN in`, `Kies een specialisme` en `Kies een behandelcode`.
Bij ongeldige invoer wordt niets opgeslagen. De veldlengtes volgen het datamodel;
een urgentie moet een bekende waarde zijn. Het BSN moet uit negen cijfers
bestaan. Het formulier en de API vereisen voor de Nederlandse postcode vier
cijfers en twee letters, met of zonder spatie. De service slaat bijvoorbeeld
`1234ab` op als `1234 AB`. De controle betreft de schrijfwijze.

Een onbekende behandelcode geeft `Kies een geldige behandelcode`. Een bestaande
code bij een ander of onbekend specialisme geeft `De behandelcode hoort niet bij
het gekozen specialisme`. Beide meldingen staan onder `errors.treatmentCode` en
er wordt niets opgeslagen. Bij geldige keuzes worden code en specialisme volgens
de catalogusspelling opgeslagen; hoofdletterverschillen en omliggende spaties in
de verwijzingsaanvraag worden daarbij genormaliseerd.

Onverwachte fouten worden centraal afgehandeld met HTTP 500 en `ProblemDetails`,
ook in Development. De foutmelding bevat een vaste Nederlandse uitleg en een
`traceId`, zonder exceptiontekst of aangeleverde patientgegevens. De centrale
afhandeling logt alleen een vaste foutmelding met deze technische trace-ID;
de standaard exceptiondiagnostiek van die afhandeling is uitgeschakeld om
exceptiontekst niet alsnog naar de logs te schrijven.

Niet-afgesproken JSON-velden worden geweigerd, waaronder een volledig dossier,
status, ID, aanmaaktijd, afspraak/tijdslot en interne opslagsleutels. Het antwoord
bevat geen patiëntgegevens. Voor een verwijzing met bijlagen gebruikt het formulier
`POST /api/referrals/with-attachments`.

Na PRI-03/04 bevestigt een huisarts de login met een e-mailcode. De API vereist
een geldig PRI-toegangstoken met de rol `Huisarts` voor aanmaken, uploaden en
zoeken op achternaam. Het overzicht `GET /api/referrals/open` vereist de rol
`Ziekenhuismedewerker`. Deze toegangsregels gelden in alle omgevingen.

| Endpoint | Rol | Gedrag |
| --- | --- | --- |
| `POST /api/referrals` | Huisarts | Slaat een open verwijzing op en koppelt deze aan het bestaande of nieuw aangemaakte patiëntrecord. |
| `POST /api/referrals/with-attachments` | Huisarts | Accepteert de verwijzing als JSON in een multipart-formulier en valideert de optionele bijlagen. |
| `POST /api/referrals/patient-lookup` | Huisarts | Zoekt op het begin van de achternaam uit de requestbody. Geeft per aanvraag maximaal tien patiënten terug met de gegevens om het formulier in te vullen. |
| `GET /api/referrals/open?page=1` | Ziekenhuismedewerker | Geeft maximaal 25 open verwijzingen per pagina, gesorteerd op aanmaaktijd en ID. Een ongeldig paginanummer geeft HTTP 400. |

De controllers verwerken de HTTP-invoer en roepen de service aan. De
verwijzingsservice valideert de invoer en de behandelcode. De repository doet
de EF Core-query's en bewaart een nieuw patiëntrecord en de verwijzing samen.
Bij een gelijktijdige registratie zoekt de repository het inmiddels opgeslagen
BSN opnieuw op en houdt de verwijzing hetzelfde patiëntrecord.

## Behandelcatalogus

De 100 zorgbehandelingen uit `zorgbehandelingen (1).csv` zijn overgenomen in
`Server/Data/SeedData/treatments.json`. Dit bestand is de versiebeheerbare bron
voor de tabel `Treatments` en wordt ingebed in de applicatie; de Downloads-map
van de ontwikkelaar is niet nodig bij opstarten of publiceren.

| CSV-kolom | Model / API-veld | Betekenis |
| --- | --- | --- |
| Zorgcode | `Code` / `code` | Unieke behandelcode, bijvoorbeeld `Z0005` |
| Omschrijving | `Description` / `description` | Zichtbare omschrijving |
| Specialisme | `Specialty` / `specialty` | Een van de 12 aangeleverde specialismen |
| Tijdsduur (kwartieren) | `DurationInQuarters` / `durationInQuarters` | Aantal kwartieren, dus 3 betekent 45 minuten |
| Kosten (€) | `CostEuro` / `costEuro` | Bedrag in euro, opgeslagen als `decimal(18,2)` |

Gelijke omschrijvingen met verschillende zorgcodes blijven afzonderlijke keuzes.
Zo hebben `Z0005` en `Z0072` allebei de omschrijving `Consult oren`, maar een
verschillende tijdsduur en prijs. Er wordt met deze gegevens geen afspraak of
factuur aangemaakt.

De migratie `AddTreatmentCatalog` voegt uitsluitend de tabel, een index op
specialisme en de referentiegegevens toe. De bestaande opstartmigraties passen
dit toe wanneer de backend opnieuw start. Omdat EF Core deze vaste gegevens met
`HasData` beheert, worden ze niet bij iedere opstart opnieuw ingevoegd.
Maak bij toekomstige wijzigingen in `treatments.json` een nieuwe migratie;
bewerk reeds toegepaste migraties niet. Pas de catalogus niet los hiervan
handmatig in de database aan.

Beschikbare catalogusendpoints:

- `GET /api/treatments/specialties`: alfabetische lijst met beschikbare specialismen.
- `GET /api/treatments?specialty=KNO`: behandelingen voor het geselecteerde
  specialisme, gesorteerd op omschrijving en vervolgens code. Gebruik de
  specialismenaam zoals teruggegeven door het eerste endpoint.

Een ontbrekend of leeg specialisme geeft HTTP 400. Een onbekend specialisme geeft
een lege lijst. De endpoints bevatten uitsluitend referentiegegevens en zijn
ook buiten Development beschikbaar. De beperkingen voor het aanmaken van
verwijzingen blijven gelden. Voorbeelden staan in `Server/Server.http` en Swagger.

De verwijzingsaanvraag houdt de bestaande velden `specialty` en `treatmentCode`.
Voor KNO kan bijvoorbeeld `Z0005` worden gebruikt; de oude voorbeeldcode `TEST-KNO`
is geen geldige cataloguskeuze meer. Er is bewust geen foreign key vanuit oude
verwijzingen toegevoegd: hun historische gegevens moeten intact blijven wanneer
de catalogus later verandert.

## Verwijzingsformulier

Via **Verwijsbrieven > Nieuwe verwijzing** opent het formulier binnen het dashboard.
Specialismen en behandelingen komen uit de API. Wisselen van specialisme wist de
behandelkeuze; oudere aanvragen worden geannuleerd. Behandelingen tonen hun code.

Met **Zoek op achternaam** kiest de huisarts de juiste patiënt uit de resultaten.
Bij gelijke namen helpen postcode en huisnummer om de patiënt te herkennen.
De gegevens van de gekozen patiënt worden ingevuld in het formulier. Bij een
nieuwe patiënt vult de huisarts de gegevens handmatig in. Bij het opslaan koppelt
de server de verwijzing via het verplichte BSN aan het juiste patiëntrecord.
De zoekaanvraag gebruikt een POST-body en het antwoord wordt niet gecachet.

Het formulier verstuurt de invoer met POST naar /api/referrals. Tijdens het opslaan
zijn de invoervelden en verzendknop uitgeschakeld. Alleen HTTP 201 geldt als
bevestiging; daarna verdwijnt de invoer en verschijnt status Open. Bij een fout
blijft de invoer behouden en verschijnt een veilige melding, eventueel met de
namen van te controleren velden. Een verbindingsfout kan betekenen dat de server
wel heeft opgeslagen; de melding vraagt daarom eerst de opslag te controleren.
Het overzicht is beschikbaar voor ziekenhuispersoneel. De huisarts ziet na
bevestigde opslag het bericht met status Open.

Patiëntgegevens worden niet in URL's, logs of browseropslag gezet. Gebruik fictieve
gegevens voor lokale tests. Vite stuurt `/api` door naar `http://localhost:5174`.
Nginx stuurt het volledige pad door naar de API-container.

## Databases voor PRI en AFS-01a

`DefaultConnection` is de database voor PRI-accounts en de planning uit AFS-03.
`ReferralConnection` bevat de AFS-01a-verwijzingen, bijlagenmetadata, catalogus en
het patiëntregister voor de zoekactie op achternaam. Zonder expliciete `ReferralConnection`
gebruikt de server dezelfde SQL Server met het achtervoegsel `_AFS01a` in de
databasenaam. De server werkt beide migratiereeksen bij bij het opstarten.

Wie al een AFS-01a-database heeft, stelt `ConnectionStrings:ReferralConnection`
in op die bestaande database en kiest voor `DefaultConnection` een aparte
database voor PRI. De AFS-01a-migratie-ID's blijven gelijk.

## Privacy en oplevering

BSN en naam identificeren de patient; postcode, huisnummer, telefoonnummer en
e-mailadres ondersteunen contact door de ontvangende zorgverlener. De geselecteerde
medische informatie, medicatie, allergieen, reden en vraagstelling ondersteunen de
beoordeling van de verwijzing. Specialisme, behandelcode en urgentie ondersteunen
de routering en planning. De tabellen hierboven beschrijven de opgeslagen velden;
het volledige huisartsendossier wordt niet overgenomen.

De bewaartermijn en de daarop aansluitende verwijder- of anonimiseringsregels
zijn nog niet door het team vastgesteld. Er is daarom geen termijn verzonnen
en nog geen automatische opschoonfunctie toegevoegd. Leg deze beslissing vast
en vermeld gegevens, doel en termijn in de AVG-sectie van de uiteindelijke PR.

De browsertest `ReferralWorkflowTests` controleert de hoofdflow met een huisarts
en een ziekenhuismedewerker. Voor oplevering gelden ook de guerrilla-test, review
en acceptatie uit de DoD. CI controleert 90% regeldekking voor de afgebakende
verwijsfunctionaliteit op de client en server.

## Controle

De twee [Lighthouse-rapporten](testbewijs/AFS-01a/lighthouse/README.md) leggen
de toegankelijkheidsscan van het ingelogde formulier en overzicht vast.

`Server.Tests/ReferralModelTests.cs` controleert beide SQL Server-migratiereeksen,
de schemaopbouw en de EF Core-koppeling van bijlagen zonder databaseverbinding.

`ReferralIntakeServiceTests` controleert validatie, serverwaarden en het voorkomen van
opslag bij fouten met een lokale testimplementatie van de repository.
`CreateReferralApiTests` gebruikt de echte HTTP-pipeline, service en repository
met een afzonderlijke SQLite-database in het geheugen per test. Opslag wordt met
een nieuwe DbContext teruggelezen. Deze tests gebruiken geen draaiende API,
browser, LocalDB of ontwikkeldatabase. Ze bewijzen geen SQL Server-specifieke
migratie-uitvoering; daarvoor blijft een aparte SQL Server-integratiecontrole nodig.
De API-tests simuleren ook een opslagfout met fictieve patientgegevens in de
exception en controleren dat de HTTP-respons en de centrale foutlog deze niet
overnemen, ook wanneer een browser een HTML-foutpagina vraagt.
De testhost schrijft uitsluitend naar de testuitvoer en vereist geen toegang
tot het Windows-systeemlogboek.

`ReferralPatientApiTests` doorloopt de e-maillogin, verificatie en sessievernieuwing
via de PRI-API en gebruikt het ontvangen toegangstoken voor een verwijzing en
zoekactie op achternaam. `OpenReferralAccessTests` controleert het overzicht met dezelfde
rolcontrole als de applicatie.

`TreatmentCatalogApiTests` controleert alle 100 codes via de 12 specialismen,
behoud van omschrijvingen, tijdsduur en bedragen, filters en ontbrekende invoer.
De tests controleren ook dat onbekende codes en onjuiste code-specialismecombinaties
worden geweigerd en een gecorrigeerde verwijzing daarna wel opgeslagen kan worden.
De migratie `AddTreatmentCatalog` is daarnaast gecontroleerd op een afzonderlijke
SQL Server-database: upgrade vanaf `InitialCreate`, behoud van een bestaande
verwijzing met een oude code, herhaald uitvoeren en terugdraaien/opnieuw toepassen.
De tijdelijke controledatabase is na afloop verwijderd.

De browserbasis `TestBase` is abstract. Alleen afgeleide EndToEnd-tests voeren
de initialisatie van SQL Server, een externe app en Chrome uit. Die tests draaien
niet parallel en zijn uitgesloten van de standaard CI-job. De bestaande
browserhelpers zijn geen onderdeel van de nieuwe unit- en API-tests.

De API-testhost schakelt startup-migrations uit met
`Database:ApplyMigrationsOnStartup=false` en maakt zelf zijn SQLite-schema aan.
Voor normaal starten blijft de standaardwaarde `true`.

```powershell
dotnet test Server/Server.slnx --configuration Release --filter "FullyQualifiedName!~EndToEnd"
```

Stop een zelf gestarte Debug-backend met Ctrl+C voordat je die opnieuw bouwt of
start. De bovenstaande testopdracht bouwt Release en gebruikt geen luisterpoort.

## Uploadfase

Het formulier accepteert optioneel PDF, JPG/JPEG en PNG: maximaal 5 bestanden,
10 MiB per bestand en 25 MiB samen. Deze limieten zijn afgestemde ontwerpkeuzes.
Met bijlagen verstuurt de client multipart naar POST /api/referrals/with-attachments:
het veld referral bevat het bestaande JSON-contract, attachments bevat de bestanden.
Zonder bestanden blijft het bestaande JSON-endpoint werken.

De server valideert aantallen, lengtes, bestandsnaam, extensie en bestandskenmerken
(signature en eindmarkering). Dit is geen volledige documentparser of virusscanner.
Alleen ingelogde huisartsen kunnen uploaden. Bestanden zijn niet openbaar te
downloaden.

Standaard staan bestanden onder LocalApplicationData/MediSharp/attachments, buiten
Git en wwwroot. Attachments:StoragePath kan een afgeschermde absolute opslagmap
instellen. Configureer die buiten de webmap, met beperkte bestandsrechten en een
blijvend volume bij hosting. De database bevat uitsluitend metadata en interne sleutels.

Bestanden worden onder gegenereerde namen geschreven, waarna verwijzing en metadata
in één SaveChanges worden vastgelegd. Validatiefouten en opslagfouten ruimen de
bestanden van die aanvraag op. Een procescrash tussen bestandsschrijven en databaseopslag
kan verweesde bestanden achterlaten; er is nog geen periodieke opruimtaak.
Er is geen databasewijziging nodig: de bestaande bijlagentabel wordt gebruikt.

Upload-integratietests gebruiken een tijdelijke map en een geïsoleerde database.
Ze controleren bytes, metadata, limieten, geweigerde bestandstypen en opruiming.
