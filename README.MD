# Medisharp

Medisharp is made of three parts:

| Folder          | What it is                                         | Tech                                             |
| --------------- | -------------------------------------------------- | ------------------------------------------------ |
| `Client/`       | Web frontend                                       | Vue 3, Vite, TypeScript                          |
| `Server/`       | REST API and database model                        | ASP.NET Core (.NET 10), EF Core, SQL Server 2022 |
| `Server.Tests/` | Unit, integration and end-to-end tests for the API | MSTest, Selenium                                 |

The database schema lives in the EF Core migrations in `Server/Migrations`. The server applies new migrations itself when it starts, so you never run SQL scripts by hand.

There are two compose files:

| File                      | Used for                                                                                    |
| ------------------------- | ------------------------------------------------------------------------------------------- |
| `docker-compose.yml`      | **Development.** Starts only SQL Server. You run the client and server on your own machine. |
| `docker-compose.prod.yml` | **Test, staging and production (Dokploy).** Runs the database, server and client together.  |

---

## Project structure and data model

The data model follows the EER diagram of the project: when code and EER differ, the EER wins. The code is grouped per epic:

`Appointments`, `Claims`, `GeneralPractitionerPortal`, `SpecialistPortal`, `PatientPortal`, `Users`, `Privacy` and `Management`.

| Where           | Grouped per epic                                                                                                            |
| --------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `Server/`       | `Models`, `Models/Enums`, `Models/DTO`, `Data/Configurations`, `Repositories`, `Services` (the interfaces in `Interfaces/`) |
| `Server.Tests/` | `PageModels`, `TestDb/DataInitializers`, `Tests/Unit`, `Tests/Integration`, `Tests/End-to-end`                              |

The namespace equals the folder. Shared base classes stay in the root of their folder, and `Server/Controllers` is not split. You rarely need a `using` for these folders: they are global usings in `Server/GlobalUsings.cs` and `Server.Tests/GlobalUsings.Models.cs`. Add a new folder there as well.

Rules of the data model that are easy to miss:

- **Patients:** a temporary patient (`IsTemporaryPatient`) needs no account. Every other patient needs an account and an email address. An email address belongs to one patient only. A patient has a postcode (`1234AB`) and house number, no street or city.
- **Insurance:** a patient is insured when there is a policy number. `HasInsurance` is computed, not stored.
- **Appointments:** every appointment has its own care code (`care_code`), also without a referral. Claims are billed with that code.
- **Referrals:** the status is the enum `ReferralStatus` (`Open`, `Ingepland`, `Afgerond`).

The database also holds tables for functionality that is not built yet, such as prescriptions, research results, permissions, invitations and consultation requests.

---

## 1. Development environment

### 1.1 What you need

- [Git](https://git-scm.com/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (or Docker Engine with the Compose plugin)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) `22.18+` or `24.12+`
- An editor: VS Code (with the _Vue (Official)_ and _C# Dev Kit_ extensions) or Visual Studio 2022+

Optional: SQL Server Management Studio, Azure Data Studio or the VS Code _SQL Server (mssql)_ extension to look inside the database.

### 1.2 Clone the repository

```sh
git clone https://github.com/medisharp-avans/medisharp.git
cd medisharp
git checkout development
```

Work on a branch from `development` and open pull requests into `development`. The test environment runs `development` and is deployed by hand in Dokploy. A merge from `development` into `main` is deployed to staging, and after approval to production (see section 2).

### 1.3 Create the `.env` file

Create a file called `.env` in the root of the repository (next to `docker-compose.yml`). Every value has a default, so the file can be empty, but it is good practice to set your own password:

```env
MSSQL_SA_PASSWORD=YourStrong!Passw0rd
MSSQL_PORT=1433
```

See [section 3](#3-environment-variables-env) for every variable. `.env*` files are in `.gitignore`. **Never commit them.**

### 1.4 Start the database

Start SQL Server (Compose creates the network and volumes for you):

```sh
docker compose up -d
```

Check that it is running:

```sh
docker compose ps
docker compose logs -f mssql_db
```

SQL Server is now reachable at `localhost,1433` with user `sa` and the password from `.env` (default `Medisharp@123`).

Stop the database with `docker compose down`. Your data is kept in the `mssqlsystem` volume. Use `docker compose down -v` to wipe it.

### 1.5 Run the server (API)

The server needs a connection string and refuses to start without one. Store it with `dotnet user-secrets`, so the password stays out of Git (`Server.csproj` already has a `UserSecretsId`). Use the password from your `.env`:

```sh
cd Server
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=Medisharp;User Id=sa;Password=Medisharp@123;TrustServerCertificate=True;"
```

`DefaultConnection` holds accounts, patients, referrals and appointments in the same database.

Trust the ASP.NET development certificate once, then start the API with the `https` profile:

```sh
dotnet dev-certs https --trust
dotnet run --launch-profile https
```

The API runs at <https://localhost:7004> (and <http://localhost:5174>). The client forwards its API calls to port 7004 (see 1.6), so use the `https` profile. Swagger UI is at <https://localhost:7004/swagger>.

What happens on startup:

- **Migrations:** pending EF Core migrations are applied to the database, so a fresh database gets all tables automatically.
- **Test data (Development only):** `DevelopmentDataSeeder` (`Server/Data/DevelopmentDataSeeder.cs`) creates a large set of fictitious data (users of every role, about 110 referrals, 250 appointments, 100 claims in every status, invoices, prescriptions and more), including a temporary patient without an account (Noor, BSN `999993653`). You can log in as `dev-huisarts@example.test` with the `DevPassword` from that file.
- For referral demos, search for Emma Testpersoon (`999994396`) or Daan Testpersoon (`999994931`). Both use [official RvIG test numbers](https://www.rvig.nl/aansluiting-testen-toetsen-bsn). The development seeder updates retained demo patients that still have their original demo BSNs on startup.

Referral intake uses the structured name on `Patient` and falls back to the account name for older patient records without those fields. For patients without an account, `Patient.Email` is the contact and invitation address. PAT-06 should link the verified account to the existing patient record. After linking, referral intake uses `User.Email` so account email changes take effect without synchronising two columns.

- **JWT:** in Development the signing key comes from `appsettings.Development.json`. That key is for local use only.

**Database from an older version:** the migrations of the EER change (December 2026) were reordered by a merge. If your development database already had `AlignModelsWithEer` before that merge, delete it once and let the server create it again:

```sh
cd Server
dotnet ef database drop
```

This deletes all data in your development database.

New migration after changing a model (needs the `dotnet-ef` tool: `dotnet tool install --global dotnet-ef`):

```sh
dotnet ef migrations add <DescriptiveName>
```

You can also open `Server/Server.slnx` in Visual Studio, pick the `https` profile and press F5.

#### Logging in during development (verification code)

Logging in takes two steps: the password, then a 6-digit code that is emailed to the user. The seeded test users (`dev-huisarts@example.test`, `dev-specialist-1@example.test`, `dev-patient-1@example.test`, …, all with password `DevWachtwoord123!`, see `Server/Data/DevelopmentDataSeeder.cs`) cannot receive real email. To read the code locally, have the server save every email as a file instead of sending it. Set `SMTP:PickupDirectory` once in `Server/`:

```sh
dotnet user-secrets set "SMTP:PickupDirectory" "bin/test-mails"
```

Or set it for a single run only:

```sh
# PowerShell
$env:SMTP__PickupDirectory = "bin/test-mails"; dotnet run --launch-profile https
# bash
SMTP__PickupDirectory=bin/test-mails dotnet run --launch-profile https
```

After a login, open the newest `.eml` file in `Server/bin/test-mails/` (any text editor works) and look for `Uw verificatiecode is: ######`. The code is valid for 10 minutes. The path is relative to `Server/`, and the folder is created automatically. The `Tests` launch profile already sets it.

When `PickupDirectory` is set, it takes priority over the real SMTP settings. Without it and without SMTP credentials, Development logs only the email subject; it does not log the recipient, message, or verification code.

New appointments send a confirmation email with their date, time, specialist, and the shared location configured as `AppointmentNotifications:Location` in `Server/appsettings.json`. Override it per environment with `AppointmentNotifications__Location` when needed.

### 1.6 Run the client (frontend)

```sh
cd Client
npm install
npm run dev
```

The app runs at <http://localhost:5173>.

The client needs no `.env` file. It always calls `/api/...` on its own address, and something in front of it forwards that to the API with the `/api` prefix kept:

- In development, Vite forwards `/api` to `https://localhost:7004` (the `proxy` in `Client/vite.config.ts`).
- In production, nginx forwards `/api` to the server container (`Client/nginx.conf`).

Because the browser only talks to the client's own address, the API needs no CORS settings. If your API runs on another address, start the client with `API_URL`, for example `API_URL=http://localhost:5174 npm run dev` (PowerShell: `$env:API_URL = "http://localhost:5174"; npm run dev`). Do not set `VITE_API_URL`: it makes the browser call the API directly, which bypasses the proxy and fails on CORS. The end-to-end tests and the CI set `API_URL` themselves.

API paths in the client always start with `/api/`, matching the `api/...` routes of the controllers. See `Client/README.md` for the folder structure and every npm script.

Other useful commands:

| Command                   | What it does                                                    |
| ------------------------- | --------------------------------------------------------------- |
| `npm run build`           | Type-check and build for production                             |
| `npm run type-check`      | Type-check only, with `vue-tsc`                                 |
| `npm run test:unit`       | Run unit tests with Vitest (watch mode)                         |
| `npm run test:ci`         | Run unit tests once, without watch mode                         |
| `npm run test:coverage`   | Run unit tests once with a coverage report in `coverage/`       |
| `npm run test:lighthouse` | Run Lighthouse CI on every route (needs `npm run build` first)  |
| `npm run test:a11y`       | Run axe accessibility checks on every route (needs a build too) |
| `npm run check`           | Lint and format check without fixing, the same as CI            |
| `npm run lint`            | Lint with oxlint and ESLint                                     |
| `npm run format`          | Format `src/` with Prettier                                     |

#### Lighthouse and accessibility checks

Both checks test the built app, so build it first. The list of pages comes from `src/router/routes.ts` (via `e2e/routes.ts`), so a new route is tested automatically.

```sh
cd Client
npm run build
npm run test:lighthouse   # reports in lighthouse-reports/
npm run test:a11y         # reports in a11y-reports/
```

Both commands start their own preview server on <http://localhost:4173>, so that port has to be free.

Both checks use your installed Google Chrome. The Lighthouse thresholds live in `lighthouserc.cjs`; the coverage settings live in `vitest.config.ts`. In CI the same checks run in the `client` and `client-quality` jobs, and the reports are uploaded as artifacts on the workflow run.

### 1.7 Run the server tests

`Server.Tests` holds three kinds of tests: `Tests/Unit`, `Tests/Integration` (against a real database) and `Tests/End-to-end` (Selenium in Chrome). Run `npm install` in `Client/` once before the end-to-end tests.

The tests read their database from `Server.Tests/appsettings.test.json`: SQL Server LocalDB on Windows. Without LocalDB, point them at the Docker database with an environment variable. The database name must end with `Test`, because the tests wipe it.

```sh
# PowerShell, only without LocalDB:
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=Medisharp_Test;User Id=sa;Password=Medisharp@123;TrustServerCertificate=True;"

# Unit and integration tests (the same as the server job in CI)
dotnet test Server/Server.slnx --filter "FullyQualifiedName!~.EndToEnd."

# End-to-end tests
dotnet test Server/Server.slnx --filter "FullyQualifiedName~.EndToEnd."
```

The end-to-end tests use the API on <https://localhost:5071> (launch profile `Tests`) and the client on <http://localhost:5173>. They start both themselves when they are not running yet: the client is built and served with `vite preview`. A client that already runs is used as it is, so stop `npm run dev` first, or give the tests another port with `$env:ClientUrl = "http://localhost:5199"`. If you start the client yourself, start it with `API_URL=https://localhost:5071`.

The `Tests` launch profile has its own LocalDB connection string, which wins over the environment variable above. Without LocalDB, start the API yourself before the end-to-end tests, with `--no-launch-profile` and the variables of the `e2e` job in `.github/workflows/ci.yml`. Set `Headless` to `true` in `appsettings.test.json` to run Chrome without a window.

### 1.8 Optional: test the production setup locally

You can build and run the full production stack on your machine before you deploy:

```sh
# copy .env.prod.example to .env.prod and fill it in first, see section 3.2
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build
```

The site is served at `http://localhost:${CLIENT_PORT}`.

To log in on this local stack:

- **Use real SMTP settings.** `SMTP_USERNAME` is also the sender of the login code, so it must be a full email address (the Purelymail mailbox) and `SMTP_PASSWORD` its password. Outside Development the server does not fall back to the console log: with wrong or missing SMTP settings, `/api/login` answers 503 and the server log shows why.
- **Create accounts with Staging.** Production has no seed data, so there is no account to log in with. Run the stack as staging and let it create the acceptance accounts (see 2.8):

  ```env
  ASPNETCORE_ENVIRONMENT=Staging
  ACCEPTANCE_EMAIL_TEMPLATE=yourmailbox+{role}@example.com
  ACCEPTANCE_PASSWORD=<at least 12 characters>
  ```

  Log in as, for example, `yourmailbox+specialist@example.com`; the code arrives in that mailbox.

When something fails, `docker compose -f docker-compose.prod.yml logs server` shows the error.

---

## 2. Test, staging and production (Dokploy)

### 2.1 How a change reaches production

Dokploy watches three branches and builds the images itself: `development` is test, `main` is staging, `master` is production. GitHub Actions only checks pull requests. It does not deploy.

```text
PR into development ──► CI (.github/workflows/ci.yml): lint, unit tests, Lighthouse/axe, server tests, end-to-end tests
merge into development  (no automatic deploy: click Deploy in Dokploy (testing) to build and deploy development)

PR into main        ──► CI + Docker build (.github/workflows/docker.yml)
merge into main     ──► Dokploy (staging) builds and deploys main

PR main → master    ──► CI + Docker build, and at least 1 approval from another team member
merge into master   ──► Dokploy (production) builds and deploys master
```

The reviewer checks the change on staging before approving the PR to `master`. That approval is the acceptance step.

| OTAP        | Where                            | Branch / trigger                          |
| ----------- | -------------------------------- | ----------------------------------------- |
| Development | your own machine (section 1)     | feature branches                          |
| Test        | GitHub Actions CI                | every pull request                        |
| Test        | Dokploy environment `testing`    | **Deploy** button, builds `development`   |
| Acceptance  | Dokploy environment `staging`    | every merge into `main`                   |
| Production  | Dokploy environment `production` | every merge into `master`, after approval |

Rules that keep production equal to what was tested:

- `master` only changes through a PR from `main`. Never commit directly on `master`. Use a merge commit, not squash or rebase, so the two branches keep the same history.
- Production builds again from the same code. It is **not** the identical image that ran on staging: base images can have changed in between.
- Check that staging really runs the newest `main` before approving. Nothing checks this automatically.

### 2.2 What runs on Dokploy

All three environments use `docker-compose.prod.yml`. It starts three services:

```text
Internet ──► Nginx Proxy Manager ──:CLIENT_PORT──► client (nginx :80) ──/api/──► server (:8080) ──► db (SQL Server :1433)
                                                   network: frontend            networks: frontend + backend   network: backend
```

- **db** runs SQL Server 2022 (Express edition by default). Data is stored in the `mssql_data` volume. It has a health check.
- **server** is built from `Server/Dockerfile`. It listens on port 8080 inside Docker and is not exposed to the internet.
- **Referral attachments** are stored in the Compose project's `referral_attachments` volume, mounted only by the server at `/app/attachments`. The volume survives a container replacement.
- **client** is built from `Client/Dockerfile`. nginx serves the Vue app and proxies `/api/*` to the server, keeping the `/api` prefix. The app is built with `VITE_API_URL=/`, so it calls the API on its own domain.

Only the client publishes a port (`CLIENT_PORT`) and needs a public domain.

### 2.3 Requirements

- A server (VPS) with Dokploy installed. Three SQL Servers (test, staging and production) need about **6 GB RAM** together, and Dokploy needs extra RAM and CPU while it builds the images.
- A domain name with DNS records for the test, staging and production hosts pointing to the Nginx Proxy Manager.
- Access to the Nginx Proxy Manager that forwards traffic to the Dokploy server. Dokploy's Traefik is not used.

### 2.4 Dokploy: one Compose service per environment

The Dokploy project `Medisharp` has three environments, `testing`, `staging` and `production`, each with one Compose service. Set all three the same way, with the values below:

1. **General** tab:
   - **Provider:** GitHub, **Repository:** `medisharp-avans/medisharp`
   - **Branch:** `development` for test, `main` for staging, `master` for production
   - **Compose Path:** `./docker-compose.prod.yml`
   - **Autodeploy:** on for staging and production, off for test (click **Deploy** when you want to test). **Trigger:** On Push
2. **Environment** tab (see [section 3.2](#32-production-docker-composeprodyml)):

   ```env
   ASPNETCORE_ENVIRONMENT=Staging   # test: Test, production: Production
   MSSQL_SA_PASSWORD=<a long, strong password, different per environment>
   MSSQL_DB_NAME=Medisharp
   JWT_KEY=<at least 32 random characters, different per environment>
   CLIENT_PORT=8091             # test: CLIENT_PORT=8092, production: CLIENT_PORT=8090
   CLIENT_URL=https://<the domain of this environment>
   ```

   Use a different `JWT_KEY` and SA password on every environment. With the same key, a login token from test or staging would also be accepted by production.

3. **Domains** tab: leave it empty. Add a **Proxy Host** in the Nginx Proxy Manager for each environment instead:

   |                       | Test                            | Staging                           | Production                      |
   | --------------------- | ------------------------------- | --------------------------------- | ------------------------------- |
   | Domain Names          | `test.medisharp.itsmichal.dev`  | `staging.medisharp.itsmichal.dev` | `medisharp.itsmichal.dev`       |
   | Scheme                | `http`                          | `http`                            | `http`                          |
   | Forward Hostname / IP | IP of the Dokploy server        | IP of the Dokploy server          | IP of the Dokploy server        |
   | Forward Port          | `8092`                          | `8091`                            | `8090`                          |
   | SSL                   | Let's Encrypt, **Force SSL** on | Let's Encrypt, **Force SSL** on   | Let's Encrypt, **Force SSL** on |

   The Forward Port must equal `CLIENT_PORT` of that environment. If the proxy manager runs in Docker, do not use `localhost` as forward host: that is the proxy's own container. Let only the proxy manager reach ports 8090, 8091 and 8092; ports published by Docker can bypass ufw.

4. **Advanced** tab: leave **Run Command** empty.

Dokploy reads the compose file from the branch it watches. A change to it only works on production after it has reached `master`.

### 2.5 GitHub: protecting `main` and `master`

Settings → Rules → Rulesets. The ruleset on `master` is what protects production, because every push to `master` is deployed:

- A pull request is required, with at least **1 approval**. The author cannot approve their own PR.
- Direct pushes and force pushes are blocked.
- The bypass list is empty, so the rules also apply to admins.
- Required status checks: the jobs of **CI** on PRs to `development`, `main` and `master`, and the jobs of **Docker build** on PRs to `main` and `master`.

A ruleset cannot require that the PR comes from `main`. The reviewer checks that.

The deploy needs no GitHub secrets. The database password, the JWT key and other runtime settings live only in Dokploy. (CI does use its own secret `CI_MSSQL_SA_PASSWORD` and variable `CI_DB_CONNECTION`.)

### 2.6 Rolling back

Revert the change on `main` with a PR, check it on staging, then merge `main` into `master`. Dokploy builds and deploys the older code.

In an emergency you can revert the PR on `master` directly (GitHub: **Revert** on the merged PR, also with an approval). Then revert the same change on `main` too. Otherwise git sees the change as already merged and a later PR from `main` does not bring it back.

A rollback does not undo database migrations.

### 2.7 Maintenance

- **Logs:** the **Logs** tab, pick `db`, `server` or `client`.
- **Backups:** the server makes a daily backup of all data itself, see [section 2.11](#211-data-backups-beh-05). For an extra backup of only the database, which lives in the `mssql_data` volume, use the **Backups** or **Volume Backups** tab in Dokploy, or make a backup by hand: open the `db` container in the **Containers** tab (or `docker exec` into it on the server) and run

  ```sh
  /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C \
    -Q "BACKUP DATABASE [Medisharp] TO DISK = N'/var/opt/mssql/data/medisharp.bak'"
  ```

- **Changing the SA password:** the password is saved inside the database the first time the volume is created. Changing `MSSQL_SA_PASSWORD` later does **not** change the real password. Change it in SQL Server first (`ALTER LOGIN sa WITH PASSWORD = '...'`), then update the variable in Dokploy and redeploy.
- **Referral attachment backups:** the daily backup of section 2.11 already contains the attachments. When you make a backup by hand, back up `referral_attachments` together with the SQL database. Restore both from the same backup point so database records still reference the right files. Use encrypted storage and encrypted backups for both volumes when they contain medical data. If a running deployment predates the attachment volume, copy its existing attachment directory into the volume, keeping the relative paths, before replacing the old server container.
- **Changing the JWT key:** update `JWT_KEY` in Dokploy and redeploy. Every token signed with the old key stops working, so all users have to log in again.
- **Database migrations:** the server applies new EF Core migrations every time it starts, so a deploy updates the schema automatically. Check a migration carefully before it reaches `development` (test data), `main` (staging data) and `master` (production data).
- **Swagger** is enabled on test and staging (`ASPNETCORE_ENVIRONMENT=Test` / `Staging`) and disabled on production.
- **HTTPS** ends at the Nginx Proxy Manager. The server only speaks HTTP on port 8080 inside Docker and reads the original scheme and client IP from the `X-Forwarded-*` headers.

### 2.8 Acceptance accounts (staging only)

With `ASPNETCORE_ENVIRONMENT=Staging`, `AcceptanceAccountSeeder` (`Server/Data/AcceptanceAccountSeeder.cs`) creates one account per role on every start. It never runs in Test or Production and never deletes data. Set on the staging service in Dokploy (**Environment** tab), then redeploy:

```env
ACCEPTANCE_EMAIL_TEMPLATE=mailbox+{role}@example.com   # {role} is required
ACCEPTANCE_PASSWORD=<at least 12 characters, not used anywhere else>
```

All accounts share the password. `{role}` becomes:

| Role                 | `{role}`               |
| -------------------- | ---------------------- |
| Patiënt              | `patient`              |
| Specialist           | `specialist`           |
| Huisarts             | `huisarts`             |
| Ziekenhuismedewerker | `ziekenhuismedewerker` |
| Administratiebeheer  | `administratiebeheer`  |
| Systeembeheerder     | `systeembeheerder`     |

Use a real mailbox that the testers can read (plus-addressing delivers every account to the same inbox): once two-step login is active, every login sends a code to that address. Changing `ACCEPTANCE_PASSWORD` changes the passwords on the next start. If a value is missing or wrong, the server starts without the accounts and logs an error. Do not change the template later: the old accounts stay in the database.

### 2.9 Read-only database login

`Database/create-readonly-login.sql` creates a login with only `db_datareader` on the MediSharp database; password hashes and refresh tokens are hidden. Run it on the server that hosts Dokploy, after the server container has started once (find the name of the `db` container with `docker ps`):

```sh
read -rs READONLY_DB_PASSWORD && export READONLY_DB_PASSWORD
docker exec -i -e READONLY_DB_PASSWORD -e READONLY_DB_USER=medisharp_readonly -e MSSQL_DB_NAME=Medisharp <db container> \
  sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -i /dev/stdin' \
  < Database/create-readonly-login.sql
```

Run it again to change the password. The password follows the rules in section 3.3 and may not contain a single quote. Never hand out `sa`.

The `db` service publishes no port, so SQL Server cannot be reached from outside Docker. Give access to it only on staging, and only after the team agreed how: over an SSH tunnel, or on a published port limited to the reviewer's IP address (ports published by Docker can bypass ufw).

### 2.10 Production accounts (one time)

Production has no seeded accounts. Create one login per role once, after the first deploy, with the `create-accounts` command in the server image (`Server/Data/CreateAccountsCommand.cs`):

1. In Dokploy, open the `production` environment, go to the **Containers** tab, open the `server` container and click **Terminal**. Alternatively, run `docker exec -it <server container> sh` on the server; `docker ps` shows the container's name.
2. Run, with a mailbox the team can read (the 2-step login code goes to it):

   ```sh
   dotnet Server.dll create-accounts "mailbox+{role}@example.com"
   ```

   `{role}` becomes the same names as in section 2.8 (`huisarts`, `specialist`, `patient`, `ziekenhuismedewerker`, `administratiebeheer`, `systeembeheerder`).

3. Copy the printed passwords into the team's password manager right away. Each account gets its own random password of 20 characters, and it is shown **only once**. It is not logged and not stored anywhere else.

The command uses the container's own database settings and stops when it is done; the running site is not affected. An email address that already exists is skipped and never changed, so running it a second time does no harm. It also means a lost password cannot be recovered this way: a new template creates new accounts, or someone with database access sets a new password. The patient account gets the fictitious BSN `000000009` and the new GP; the specialist gets the specialism `Algemeen`.

### 2.11 Data backups (BEH-05)

`BackupBackgroundWorker` makes one backup of all data per day, after 03:00 Dutch time, and then deletes the expired ones. It checks every 15 minutes, so a backup that was missed or failed is made as soon as possible. A backup is one zip file with only data, not the application:

- `database-1.bak`: a full SQL Server backup, checked with `RESTORE VERIFYONLY`. A database above 1 GB is split over several files (`database-2.bak`, ...).
- `attachments/`: the uploaded referral attachments.

| Type    | Which backup              | Kept for  | Setting                          |
| ------- | ------------------------- | --------- | -------------------------------- |
| Yearly  | the first one of a year   | 10 years  | `Backup__YearlyRetentionYears`   |
| Monthly | the first one of a month  | 10 months | `Backup__MonthlyRetentionMonths` |
| Daily   | all others                | 10 days   | `Backup__DailyRetentionDays`     |

The schedule is the client's proposal and still has to be confirmed, also for the legal side. The backups are not the archive: medical records must be kept for at least 20 years after the last change (WGBO), and that happens in the live database. The settings are in the `Backup` section of `appsettings.json`, with `Backup__Time` for the time of day. The newest backup is never deleted, even when it is expired. The table `backups` lists every backup; `deleted_at` is filled in when the file is gone.

**Turning it on.** Backups run when the feature flag `backups` is on (section 3.6) and `Backup__Directory` is set. `docker-compose.prod.yml` sets the folder. In production the flag is still off, like every feature that is not accepted yet. In local development no folder is set, so nothing happens until you run `dotnet user-secrets set "Backup:Directory" "<folder>"`.

**Where the files are.** By default in the Docker volume `data_backups`, on the same disk as the database. That does not protect against losing the disk or the server. Set `BACKUP_STORAGE` to a folder on hardware of the system administrator, for example a mounted NAS, and give the server's account access to it once:

```sh
sudo install -d -m 0700 -o 1654 /srv/medisharp-backups   # then set BACKUP_STORAGE=/srv/medisharp-backups
```

Use a separate folder per environment: every environment deletes expired backups in its own folder.

**Security.** A backup contains medical data and also the keys that decrypt the encrypted columns, and the zip itself is not encrypted. Store it on an encrypted disk that only the system administrator can read.

**Checking.** Look for `Backup ... is made` or `The backup failed` in the log of `server`.

**Restoring.** This replaces all current data. Take the container names from `docker ps`, and run on the server that hosts Dokploy:

```sh
docker stop <server container>
unzip medisharp-<time>-<type>.zip -d restore

# Database. With several .bak files: copy them all and list them all, separated by commas: DISK = N'...', DISK = N'...'
docker cp restore/database-1.bak <db container>:/var/opt/mssql/data/
docker exec <db container> sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b \
  -Q "RESTORE DATABASE [Medisharp] FROM DISK = N'"'"'/var/opt/mssql/data/database-1.bak'"'"' WITH REPLACE"'
docker exec -u root <db container> rm /var/opt/mssql/data/database-1.bak

# Attachments. Skip this when the zip has no attachments folder.
docker cp restore/attachments/. <server container>:/app/attachments/
docker start <server container>
docker exec -u root <server container> chown -R app /app/attachments

rm -r restore
```

The server applies newer migrations when it starts, so an older backup works with the current version. Data that was deleted after the backup was made is back after restoring. Delete it again, for example when a patient asked for it (GDPR).

---

## 3. Environment variables (`.env`)

Compose reads variables from a `.env` file in the same folder as the compose file. Locally you create this file yourself. On Dokploy you fill in the **Environment** tab and Dokploy creates the file.

### 3.1 Development (`docker-compose.yml`)

All variables are optional.

| Variable            | Default                                      | Description                                                               |
| ------------------- | -------------------------------------------- | ------------------------------------------------------------------------- |
| `MSSQL_SA_PASSWORD` | `Medisharp@123`                              | Password of the `sa` user.                                                |
| `MSSQL_PORT`        | `1433`                                       | Port on your machine for SQL Server. Change it if 1433 is already in use. |
| `MSSQL_IMAGE`       | `mcr.microsoft.com/mssql/server:2022-latest` | SQL Server Docker image.                                                  |
| `MSSQL_PRODUCT_ID`  | `Developer`                                  | SQL Server edition (`Developer`, `Express`, ...).                         |

Example `.env`:

```env
MSSQL_SA_PASSWORD=Medisharp@123
MSSQL_PORT=1433
```

### 3.2 Production (`docker-compose.prod.yml`)

Used for test, staging and production on Dokploy, and locally to test the production setup (section 1.8).

| Variable                    | Required | Default                                      | Description                                                                                                                                 |
| --------------------------- | -------- | -------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| `MSSQL_SA_PASSWORD`         | **Yes**  | none, the deploy stops if it is missing      | Password of the `sa` user. Also used in the server's connection string.                                                                     |
| `JWT_KEY`                   | **Yes**  | none, the deploy stops if it is missing      | Secret key that signs the login tokens (JWT). At least 32 characters, e.g. `openssl rand -base64 48`.                                       |
| `ASPNETCORE_ENVIRONMENT`    | No       | `Production`                                 | `Test` on test, `Staging` on staging, `Production` on production.                                                                           |
| `MSSQL_DB_NAME`             | No       | `Medisharp`                                  | Name of the database the server connects to.                                                                                                |
| `MSSQL_IMAGE`               | No       | `mcr.microsoft.com/mssql/server:2022-latest` | SQL Server Docker image.                                                                                                                    |
| `MSSQL_PRODUCT_ID`          | No       | `Express`                                    | SQL Server edition. Express is free for production. Other editions need a license.                                                          |
| `ACCEPTANCE_EMAIL_TEMPLATE` | No       | empty                                        | Staging only: email address of the acceptance accounts, with `{role}` (section 2.8).                                                        |
| `ACCEPTANCE_PASSWORD`       | No       | empty                                        | Staging only: password of the acceptance accounts (section 2.8).                                                                            |
| `CLIENT_PORT`               | **Yes**  | none, the deploy stops if it is missing      | Port on the host for the website: `8092` on test, `8091` on staging, `8090` on production, `8080` locally.                                  |
| `SMTP_USERNAME`             | **Yes**  | none, the deploy stops if it is missing      | Full email address of the mailbox that sends the login codes (also the sender).                                                             |
| `SMTP_PASSWORD`             | **Yes**  | none, the deploy stops if it is missing      | Password of that mailbox.                                                                                                                   |
| `CLIENT_URL`                | **Yes**  | none, the deploy stops if it is missing      | Public address of the website, e.g. `https://medisharp.nl`. Used for the link in the password reset email. `http://localhost:8080` locally. |
| `BACKUP_STORAGE`            | No       | the Docker volume `data_backups`             | Folder on the host for the daily data backups, as an absolute path (section 2.11).                                                          |

For running locally, copy `.env.prod.example` to `.env.prod` and fill in the values. It runs as `Staging`, so the acceptance accounts are created and you can log in (see 1.8).

### 3.3 Password rules

SQL Server will not start if the `sa` password is too weak. It must:

- be at least **8 characters** long, and
- contain characters from at least **three** of these four groups: uppercase letters, lowercase letters, digits, symbols.

Avoid `;` in the password, because it breaks the connection string. Avoid `$`, because Compose reads it as the start of a variable (write `$$` if you really need one). The `$` rule applies to `JWT_KEY` too. `openssl rand -base64` never produces a `$`.

### 3.4 Variables the server receives

Apart from `ASPNETCORE_ENVIRONMENT`, you do not set these in `.env`. `docker-compose.prod.yml` builds them for the server container:

| Variable                               | Value                                                                                                            |
| -------------------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| `ASPNETCORE_ENVIRONMENT`               | `${ASPNETCORE_ENVIRONMENT}` (default `Production`)                                                               |
| `ASPNETCORE_HTTP_PORTS`                | `8080`                                                                                                           |
| `ConnectionStrings__DefaultConnection` | `Server=db,1433;Database=${MSSQL_DB_NAME};User Id=sa;Password=${MSSQL_SA_PASSWORD};TrustServerCertificate=True;` |
| `JWT__Token`                           | `${JWT_KEY}`                                                                                                     |
| `SMTP__Username`                       | `${SMTP_USERNAME}` (the Purelymail address that sends the login codes)                                           |
| `SMTP__Password`                       | `${SMTP_PASSWORD}`                                                                                               |
| `PasswordReset__ClientUrl`             | `${CLIENT_URL}` (start of the link in the password reset email)                                                  |
| `Attachments__StoragePath`             | `/app/attachments` (the `referral_attachments` volume)                                                           |
| `Backup__Directory`                    | `/app/backups` (`BACKUP_STORAGE`, or the `data_backups` volume)                                                  |
| `AppointmentNotifications__Location`   | `Onderwijsboulevard 215, 5223 DE 's-Hertogenbosch`                                                               |

Locally: `dotnet user-secrets set "SMTP:Username" "..."` and `dotnet user-secrets set "SMTP:Password" "..."` in `Server/`. Without them, Development logs the login code to the console instead of mailing it.

In code you read the connection string with `builder.Configuration.GetConnectionString("DefaultConnection")` and the JWT settings through `JwtOptions` (section `Jwt`).

### 3.5 Insurer API (claims, DEC-01)

Submitted claims are sent to the insurer by a background worker (`InsurerBackgroundWorker`). The settings are in the `Insurer` section of `appsettings.json` and are read through `InsurerOptions`. They are checked at startup: the server does not start when a value is invalid. Override them with environment variables, for example in the `environment` of the server in `docker-compose.prod.yml`, or locally with `dotnet user-secrets set "Insurer:UseFake" "false"`.

| Variable                       | Default                              | Description                                                                                                                                                       |
| ------------------------------ | ------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Insurer__UseFake`             | `true`                               | `true` uses `FakeInsurerClient`, which answers with fixed rules instead of calling the API. The real insurer API does not exist for this project, so leave it on. |
| `Insurer__BaseUrl`             | `https://api.zorgverzekeraar.nl/v1/` | Base URL of the insurer API (`POST declaraties`). Must be a valid URL, also when `UseFake` is `true`.                                                             |
| `Insurer__PollIntervalSeconds` | `30` (`10` in Development)           | How often the worker sends the submitted claim lines that have no answer yet. Between 5 and 86400.                                                                |
| `Insurer__TimeoutSeconds`      | `10`                                 | Timeout of one request to the insurer. Between 1 and 300.                                                                                                         |

Rules of the fake insurer, so you can predict its answers in a demo: a policy number containing `ONGELDIG` is rejected as an invalid policy number, an amount above € 1000 is rejected because the maximum is reached, and all other lines are reimbursed in full, partly (80%) or not at all, always the same for the same policy number and treatment code.

### 3.6 Feature flags

Feature flags decide per environment which parts of the application are live, so you can merge unfinished work without showing it in production. The backend decides what is on; the client asks for it once at startup (`GET /api/features`).

| Flag                        | Blocks (server)                                                         | Hides (client)                                | Development, Test, Staging | Production | User story                        |
| --------------------------- | ----------------------------------------------------------------------- | --------------------------------------------- | -------------------------- | ---------- | --------------------------------- |
| `login`                     | `login`, `login/refresh`, `logout`, `me`                                | Login page                                    | on                         | on         | PRI-03                            |
| `twoFactor`                 | `login/verify` (verification code)                                      | (code step of the login page)                 | on                         | on         | PRI-04                            |
| `passwordReset`             | `password/forgot`, `password/reset`                                     | Password pages and the links to them          | on                         | off        | BEH-03 (reset)                    |
| `profile`                   |                                                                         | Profile page and the profile menu link        | on                         | on         | -                                 |
| `appointments`              | `GET appointments`                                                      | Appointment overview                          | on                         | off        | Overview for AFS-04a/04b, PAT-02b |
| `appointmentPlanning`       | `appointments/manual`, `PlanningController`                             | New appointment page                          | on                         | off        | AFS-03                            |
| `appointmentAutoScheduling` | Automatic planning on referral intake, `appointments/overdue-referrals` | Overdue notices and referral planning reasons | on                         | off        | AFS-06                            |
| `appointmentCancel`         | `appointments/{id}/cancel`                                              | Cancel button                                 | on                         | off        | AFS-04a                           |
| `appointmentReschedule`     | `appointments/{id}/available-slots` and `reschedule`                    | Reschedule button                             | on                         | off        | AFS-04b                           |
| `calendarSync`              | `CalendarController`                                                    | Calendar card on the profile page             | on                         | on         | AFS-07                            |
| `referrals`                 | `ReferralsController` (incl. `api/treatments`)                          | Referral pages                                | on                         | off        | AFS-01a                           |
| `medicalFile`               |                                                                         | Medical file page                             | on                         | off        | PAT-01 (not built yet)            |
| `prescriptions`             | `prescriptions/mine`                                                    | Prescriptions in the medical file             | on                         | off        | PAT-02a                           |
| `patients`                  |                                                                         | Patients page                                 | on                         | off        | -                                 |
| `medicalResults`            |                                                                         | Medical results page                          | on                         | off        | HUI-02 (not built yet)            |
| `auditTrail`                | `AuditLogsController`                                                   | Audit trail page                              | on                         | off        | PRI-02                            |
| `claims`                    | `ClaimsController`                                                      | Claims page (Declaraties)                     | on                         | off        | DEC-03 (and the claims page)      |
| `claimsSubmit`              | `ClaimsController`: `claims/batches`                                    | Selection and submit button (DEC-01)          | on                         | off        | DEC-01                            |
| `backups`                   | `BackupBackgroundWorker` (daily data backups)                           |                                               | on                         | off        | BEH-05                            |

`login` and `twoFactor` belong together: login only works when both are on.

ASP.NET reads `appsettings.json` first and then the file of the environment (`ASPNETCORE_ENVIRONMENT`), which overrides it:

- `appsettings.json`: the production values. Every environment starts from these, so a flag stays off unless an environment turns it on.
- `appsettings.Development.json`, `appsettings.Test.json` (test) and `appsettings.Staging.json` (acceptance): every feature on.

A flag that is missing counts as off. `FeatureConfigurationTests` fails when a flag is missing from `appsettings.json` or is off in Development, Test or Staging. The client tests start with every flag on (`Client/src/__tests__/setup.ts`).

To add a flag:

1. Add the name to `Feature` in `Server/Extensions/FeatureFlags.cs` and `Client/src/features.ts`. Add it as `false` to `appsettings.json` and as `true` to `appsettings.Development.json`, `appsettings.Test.json` and `appsettings.Staging.json`.
2. Block the endpoints with `[RequiresFeature(Feature.X)]` on the controller or action. They return `404 Not Found` while the flag is off. **This is the real block**, because client code can be changed in the browser.
3. Hide the page with `meta: { feature: 'x' }` on the route in `Client/src/router/routes.ts` (plain text: `e2e/routes.ts` loads that file in Node, which does not know the `@/` alias; the type check still rejects unknown names). The router then sends the URL to 404 and the navigation hides the menu item. For links and parts of a page use `isFeatureEnabled(Feature.X)` from `@/features`.

When a story is accepted, set its flag to `true` in `appsettings.json`, without changing any other code. To turn a feature off on test or acceptance only, set it to `false` in that environment's file. `GET /api/features` is public, so never put secret values in `Features`.
