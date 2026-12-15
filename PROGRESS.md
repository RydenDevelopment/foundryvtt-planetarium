# Progress

## Done
- 2026-12-07: Repo initialised with Git Flow (`main`, `develop`, feature branches).
- Skeleton (merged to `develop` from `feature/skeleton`):
  - Solution: Core, Data, Web, Data.Tests on .NET 10.
  - Data layer: `instances` and `worlds` tables, MySQL + SQLite contexts with their own migrations,
    RawSql and Linq repositories behind `Storage:QueryMode`.
  - Tests: 9 repository tests x 4 combinations (RawSql/Linq x SQLite/MySQL) = 36, all pass.
    MySQL tests run only when `PLANETARIUM_TEST_MYSQL` is set (see CLAUDE.md).
  - Minimal Blazor shell: home page shows provider, query mode and database status.
  - Dockerfile and `compose.dev.yaml` (MySQL 8.4, optional `app` profile).
  - Docs: CLAUDE.md, docs/BRIEF.md, docs/COURSE-NOTES.md, docs/sql schema scripts, REFLECTION.md template.
- README rewritten as a project description (audience, v1 features, glossary, disclaimers incl. AI disclaimer).
- INSTALLATION.md: requirements, Docker and from-source setup, configuration reference, database, tests, troubleshooting.
  The SQLite `docker run` example was verified against the built image.
- Verified on MySQL:
  - App connects and migrates in both RawSql and Linq mode (`dotnet run`).
  - Image builds; `docker compose -f compose.dev.yaml --profile app up -d --build` serves http://localhost:8080 and connects.
  - The COURSE-NOTES workflow (run `SET` lines, paste the query) works in the mysql client.

- Foundry test stack in `deploy/testing/` (felddy/foundryvtt:14.371): `dev` instance, per-instance secrets and
  settings files, local override on 127.0.0.1:30000, optional `cloudflared` (profile `tunnel`).
  Verified locally on 2026-12-07: login, download, install, licence key applied, server listening,
  `/` redirects to the licence agreement (accepting it is the user's step).
- Base stack in `deploy/` (Planetarium + MySQL 8.4 + docker-socket-proxy, networks backend/admin/foundry).
  Verified 2026-12-07: app connects, Docker API through the proxy works (`/secrets` returns 403), the admin
  network has no internet, Planetarium reaches the test instance at `http://dev:30000`.
- Spike: creating a Foundry container through the Docker API (version tag, name/hostname, port, labels,
  secrets bind mount) works. Cleaned up afterwards.
- One-file install: `deploy/compose.yaml` runs with no `.env` and no repo (all defaults, MySQL random root
  password, TCP healthcheck). Verified from an empty folder: first start shows Connected without errors.
  `compose.build.yaml` builds from source.
- INSTALLATION.md is user-facing: Quick setup (download compose.yaml, `docker compose up -d`), then Custom
  setup and Troubleshooting. Developer setup moved to CONTRIBUTING.md; `deploy/README.md` explains the design.
- GitHub environment `foundry-integration` holds FOUNDRY_USERNAME, FOUNDRY_PASSWORD and
  FOUNDRY_LICENSE_KEY, with the user as required reviewer. Values not yet proven by a workflow run.

- `feature/foundry-compose` merged into `develop` (PR #2).
- Image publishing: `.github/workflows/publish-image.yml` builds amd64 + arm64 on `v*.*.*` tags and pushes
  to ghcr.io (`X.Y.Z`, `X.Y`, `latest`). Dockerfile cross-compiles; both platforms built locally and the
  amd64 image ran with SQLite (Connected, data owned by UID 1654).

- Release 0.1.0 done (2026-12-07): PR #4 merged into `main`, tag `v0.1.0` published the image to
  ghcr.io (package is public), `main` merged back into `develop`.

## In progress
- `feature/data-model` ready for PR into `develop` (from the user's `temp/data-model`, which can be deleted
  once merged): the course data model in [docs/DATA-MODEL.md](docs/DATA-MODEL.md), steps 1-6 decided with
  the user, schema built (14 tables, `DataModelV1` migration for MySQL and SQLite, hand-edits documented in
  step 7), launch world replaces `is_active`, the hand-written SQL lives in `Repositories/Sql/Queries/`
  and the `RawSql` query mode is renamed `Sql` (old value still accepted). 52/52 tests pass on SQLite and
  MySQL; upgrading a 0.1.0 database with data was verified on both.
- `feature/running-instances` (branched from `feature/data-model`, so its PR waits for that one):
  first shipped part built and tested end to end (2026-12-10):
  - generic repository (`IRepository<TEntity, TKey>`, paging default 50 / max 200, `LinqRepository`,
    `SqlRepository`); Licence, Secret and Setting are CRUD-only entities.
  - UI shell: sidebar (Overview, Systems, Backups, Vault, Event log, Settings; unbuilt pages "coming soon"),
    dark/light/match-system theme saved in `settings` (`ui.theme`), Settings page.
  - `Planetarium.Docker` (Docker.DotNet.Enhanced 4.6, `DockerClientBuilder`): discovery (felddy image or
    `planetarium.managed=true`), `/api/status` on the `foundry` network or a published port (dev),
    `DockerController` start/stop/restart (30 s stop grace).
  - `IInstanceRepository.SearchAsync`: LIKE (escaped with '!'), LEFT JOIN licence and launch world,
    GROUP BY world count, sort by `CASE` on `@Sort` (no dynamic SQL), paging. Sql + Linq.
  - `/systems`: expandable rows (worlds, container, start/stop/restart, edit, remove with confirm),
    search, sortable headers, paging, "Found, not registered", 15 s auto-refresh. Register/edit form
    `/systems/register` and `/systems/{id}/edit` (prefill from container, shared-licence warning, launch
    world). No separate detail page: the expanded row is the detail view (user's UI choice).
  - Overview page: registered, running, in session, players online.
  - 88/88 tests pass on SQLite and MySQL 8.4. Tested in the browser against MySQL with busybox stand-ins
    for Foundry (no Foundry on this computer).
  - Also tested in Docker (2026-12-10): the image built from the Dockerfile, run with deploy/compose.yaml,
    found stand-ins on the `foundry` network through the socket proxy (by label and by image name),
    saved registers and edits to MySQL, and started/stopped a container. This found and fixed a
    missing `blazor.web.js` in the image (`RequiresAspNetWebAssets` in Planetarium.Web.csproj).
  - Verified against real Foundry 14.371 (2026-12-10, `server/views/api.mjs`): `/api/status` returns
    `active` and `version`, plus `world`, `system`, `systemVersion`, `users` and `uptime` while a world
    runs. The real Foundry test stack (deploy/testing) runs on this computer now.

- `feature/create-instance` (branched from `feature/running-instances`, PR #7 still open):
  "New system" creates real Foundry servers (2026-12-11). `IFoundryCredentials` (temporary
  `JsonFileCredentials` reading the felddy secrets file; the Vault replaces it), `IFoundryVersions`
  (Docker Hub tags, plain versions only, default from `Foundry:DefaultVersion`), `DockerProvisioner`
  (pull image, own volume, generic name `foundry-xxxxxx` = stable hostname, first free port from 30000
  on all addresses, retries the next port if something outside Docker holds it, env vars as the test
  stack, labels; removes its new volume if a later step fails). Tested end to end: created a real
  Foundry 14.371 on port 30001 with the user's login from deploy/testing/secrets/dev.json
  (made group-readable, chmod 640, mounted through `deploy/testing/planetarium.yaml`).

- Archive instead of remove (2026-12-11, user's choices), done on `feature/create-instance`:
  - Plan: migration `InstanceArchive` adds `instances.archived_utc datetime(6) NULL` (same pattern as
    `worlds.archived_utc`), for both MySQL and SQLite. Only adds a nullable column: existing rows stay
    as they are (not archived). Down drops the column.
  - State before: schema = `DataModelV1`. Databases affected: the local test MySQL in the
    `planetarium_mysql-data` volume (test data only: two systems) and the in-memory test databases.
    No real instance data involved, so no backup is taken; the test MySQL can be recreated.
  - Archive stops the server and sets `archived_utc`; Restore clears it and starts the server.
  - The Systems page's "Found, not registered" becomes "Archived": archived systems plus Foundry
    containers never registered. Servers without the `planetarium.managed` label get a "Not managed by
    Planetarium" pill and can't be deleted from Planetarium.
  - Delete permanently (managed only, typed-name confirmation): container, its data volume and the row.
  - Done and tested: 92/92 data tests on SQLite and MySQL 8.4, 18/18 Docker tests. Migration applied
    to the test MySQL (it only ran the ALTER). In the browser: created a throwaway server, archived it
    (stopped, moved to Archived), restored it (started, same port), archived and deleted it permanently
    (container and volume gone; other servers untouched). The dev server shows the pill, no delete.
  - Note: the binlog shows the three test systems were removed with the old Remove button at
    15:25 CET, before this change; their servers (foundry-018523, foundry-8ad544, foundry-dev-1) keep
    running and now show under Archived as not set up in Planetarium.

- Players as connected/accounts (2026-12-11), on `feature/create-instance`: `/api/status` gives only the
  connected count, so the account total comes from Foundry's `getJoinData` socket.io request (what
  the join page uses; no sign-in). `FoundryUserAccounts` keeps one Foundry session per server (each
  /join visit makes a 24-hour session) and caches the count for a minute. Foundry 13 takes the
  session as a query parameter, 14 as a cookie; both are sent, plus a matching Origin (14 checks it).
  Tested from inside Docker: 0/1 with nobody signed in, 1/1 with the GM signed in, on Foundry 13.351
  (Ravenloft) and 14.371 (Rime of the Frostmaiden, world icewind-dale).

- World card and action drawer (2026-12-11), on `feature/create-instance`: `FoundryJoinData` (was
  `FoundryUserAccounts`) reads the running world's join data: title, description (HTML reduced to
  text; script/style dropped), next session, last played (JS date string), background, users (name,
  role, online only). Live only, not stored; cached 10 s. Server buttons moved to a drawer attached
  under the system card. Tested on 14.371 (Icewind Dale) and 13.351 (Curse of Strahd).
  The background loads from the hostname when one is set, else from the local port.

- All worlds per server (2026-12-11), on `feature/create-instance`: getJoinData only covers the running
  world and the setup page needs the admin key, so `DockerWorldSource` reads `Data/worlds/*/world.json`
  with a helper container: the server's own image, its /data mounted read-only, network none, label
  `planetarium.helper` (never counted as a server), removed after; cached a minute per server, ~0.4 s.
  No EXEC permission needed on the socket proxy. `WorldScanner` syncs the worlds table (add, retitle,
  archive missing, un-archive returning); a failed read changes nothing. Tested: Faerûn shows Sword
  Coast (running, next session, description) and Icewind Dale; Ravenloft 1; rows in MySQL correct.
  Not covered by automated tests: WorldScanner's sync (lives in Web, which has no test project).

## Course deadline: Wednesday 2026-12-16 (2-3 working days available)
The course criteria (14 points: ER diagram, tables and keys, 1:N and M:N, test data, CRUD, WHERE/LIKE,
sorting and paging, JOINs, a GROUP BY report, a VIEW, explicit and parameterised SQL from C#, security,
design reasoning) come before every other increment. The user makes the design choices and must be able
to explain them, so each decision is put to the user, never made silently.

Plan:
1. Day 1: DATA-MODEL steps 4-6 (columns and types, keys and constraints, normalisation), then EF
   migrations for both providers and refreshed `docs/sql/*-schema.sql`.
2. Day 2: seed data (`docs/sql/seed.sql`), the course queries (search with LIKE + paging, JOINs,
   GROUP BY report, VIEW) and the C# repositories that run them (Sql + Linq).
3. Day 3: a small UI to demo it (Instances page with search and paging, Backups report) and the course
   report (application description, security: privileges, SQL injection, referential integrity).
- Scope: all 14 tables get a schema and seed data; C# code only where the criteria need it
  (instances, licences, worlds, backups). Events, notifications and schedules stay schema + seed only.
- CI pipeline is postponed until after the deadline.

## Next step
1. `feature/course-sql` (from develop after PR #8 was merged): seed data done (2026-12-11).
   - Choices by the user: "your campaigns" story with ~6 systems, fixed dates (Sept-Dec 2026), plain
     INSERTs, and a separate script loaded and removed from the UI (Settings > Course demo data), to be
     removed after the presentation.
   - `docs/sql/seed.sql` + `seed-remove.sql` (ids from 1001, `demo/` secrets, `demo.loaded` marker),
     embedded in Planetarium.Data, run by `Demo/DemoData.cs` in one transaction. Test
     `Demo_data_loads_next_to_real_data_and_removes_only_itself`; 120/120 tests pass on SQLite and MySQL.
     Checked in the UI on SQLite. Remove `Demo/`, the embedded resources and the Settings section after
     the course.
2. VIEW and GROUP BY report done (2026-12-11). User's choices: view `v_backup_overview`, report
   "backups per system", shown on the Event log page as a Reports section with a dropdown and a Generate
   button (so more reports can be added); a second report "events per system" sits in the same dropdown.
   `BackupOverviewView` migration (hand-written CREATE VIEW, both providers), `IReportRepository`
   (Sql + Linq), 132/132 tests pass on SQLite and MySQL, checked in the UI with the demo data.
   Event log also lists the events (newest first, paged, `EventQueries.Latest`, `IEventRepository`).
   Test stack cleared on the user's request (Foundry servers, their volumes and the database deleted)
   and restarted with this branch's image; the user loads the demo data from Settings.
3. `feature/course-security` (from develop after PR #9 was merged): security done (2026-12-12).
   - User's choices: two MySQL users (`planetarium_app` rows only, `planetarium_migrator` owns the
     database and runs the migrations), no report user, injection shown with a write-up plus tests, the
     write-up in REFLECTION.md (marked as Claude's draft for the user to rewrite).
   - `ConnectionStrings:MySqlMigrations` (optional), users created by an inline MySQL init script in
     `deploy/compose.yaml` and `compose.dev.yaml`, `docs/sql/security.sql`, `MySqlPrivilegeTests`,
     more injection tests. 123/123 Data tests on MySQL 8.4. Fresh install and the documented 0.1.0
     upgrade (rename `planetarium` to `planetarium_migrator`, add `planetarium_app`) both tested on a
     throwaway stack.
   - The user's test stack (`planetarium_mysql-data`) still has the single `planetarium` user: before
     running this branch's compose file there, do the upgrade step in INSTALLATION.md (root password
     from `docker compose logs mysql`, before the mysql container is recreated) or use the
     `MYSQL_APP_USER`/`MYSQL_MIGRATOR_USER` fallback.
   - Still to do for the course: the course report (app description, design reasoning), the user's
     REFLECTION.md, the demo script and a run-through. Done: where each criterion is met
     (`docs/COURSE-CRITERIA.md`, PR #11).
4. `feature/vault-backups` (from develop after PR #11 was merged): the Vault and Backups pages show
   the demo data (2026-12-14). Read-only for now; each list is a section with room for its add/edit/delete
   actions later.
   - Vault: licences with the systems using them (Shared badge; this is the licence-sharing query) and
     every key with what uses it. Secret values are never selected.
   - Backups: history from `v_backup_overview` (newest first, filter by system name), schedules with their
     world and destinations (M:N), destinations with copies, failed copies, stored size and schedules.
   - `IVaultRepository` and `IBackupRepository`, Sql + Linq. Paging of a parent list and its M:N
     children uses the same page again in a derived table. 147/147 data tests on SQLite and on a
     throwaway MySQL 8.4; destination totals checked against numbers worked out from seed.sql.
   - Review stack: compose project `planetarium-review` (deploy/compose.yaml + compose.build.yaml, no
     .env, fresh volumes) on http://localhost:31000 with the demo data loaded. The user's own stack
     (`planetarium`) and its volumes are untouched. Remove with
     `docker compose -p planetarium-review down -v` from `deploy/`.
5. `feature/vault-crud` (from develop after PR #12 was merged): Vault CRUD for 1.0 (2026-12-14).
   - User's choices: admin keys are copied (the unique `admin_key_secret` stays, no schema change),
     encryption with ASP.NET Core Data Protection and the key ring in the data volume (`/app/data/keys`),
     keys named by the user with a suggested name.
   - `SecretStore` (encrypt/decrypt, `SecretUnreadableException` for demo data or a lost key ring),
     `IVaultRepository.AddLicenceAsync`/`DeleteLicenceAsync` and `IInstanceRepository.AddWithKeysAsync`
     (transactions, Sql + Linq), `DbConstraint` for duplicate and foreign-key errors. Vault page:
     Foundry account, licences and keys with add/edit/delete. New system: licence and admin key are
     none, from the Vault (admin key copied) or new. `JsonFileCredentials` and `Foundry:CredentialsFile`
     are gone; `deploy/testing/planetarium.yaml` no longer mounts dev.json.
   - 179/179 data tests on SQLite and on a throwaway MySQL 8.4. Checked on the review stack: add licence
     and key, values stored as `CfDJ8...`, deleting a licence's key refused, New system choices and the
     taken-name check before any server is made. Not checked: creating a real server with Vault keys
     (needs the user's own login or download link).
   - Admin user name (Foundry 14): left out on the user's choice (see Later).
   - Merged as PR #13. Also: keys and licences are renamed, never given a new value (rename = copy row,
     move references, delete old, in one transaction); the foundryvtt.com login is checked with the site
     before saving.
6. Release 0.5.0 (2026-12-14): `release/0.5.0` from develop after PR #13, changelog dated, PR into
   `main`. After the user merges it: tag `v0.5.0` on main (publishes the image to ghcr.io through
   `publish-image.yml`), then merge `main` back into `develop`.
   Done 2026-12-14: v0.5.0 tagged and published (0.5.0, 0.5, latest; amd64 + arm64). The publish run hung
   uploading its build cache after the push and was cancelled; `bugfix/publish-cache` caps the cache
   upload (5 min, errors ignored) and the build step (30 min).
   Release 0.5.1 (2026-12-14) checks that fix: PR into `main`, then tag `v0.5.1`, then merge back.
7. Last check before handing in (2026-12-14), `bugfix/docs-match-app`: schema files match the
   migrations, 195/195 data tests on SQLite and MySQL 8.4. Docs fixed where they no longer matched the app
   (Keys query, Vault not read-only, server creation, 14 tables), and a "Known limitations" table added to
   COURSE-CRITERIA.md (a draft to reword before handing in).
8. After the course: CI build pipeline (GitHub Actions, Linux + Windows, MySQL service, a job that checks
   the `foundry-integration` secrets).

## Later (to-do)
- Set in Planetarium what the Foundry test stack's files still hold (`deploy/testing/.env`,
  `instances/<service>.env`): the Cloudflare Tunnel token (Settings). The login, licence keys and admin
  keys are in the Vault since `feature/vault-crud`. Requested by the user 2026-12-10.
- How the UI handles these when they aren't set:
  - Show what's missing where it matters (on the system's row and its edit page, and a "needs setup"
    count on the Overview), with a link to where it's set. Never fill in a made-up default.
  - Actions that need a missing value (create a server, download Foundry, open the tunnel) say why
    they can't run and what to set, instead of failing inside Docker.
  - Say which values are optional and what happens without them (e.g. no licence key: Foundry asks
    for one on first start; no hostname: only the local link is shown).
- Creating a server: record it in `jobs` (needs a `Create` job type: schema change and migration).
- Foundry 14 admin user name (`adminUsername` in `Config/options.json`): optional, shown for version 14+,
  blank keeps password-only. The felddy image has no setting for it and rewrites options.json on every
  start, so it needs felddy support or Planetarium writing the config itself (`CONTAINER_PRESERVE_CONFIG`).
  Left out of 1.0 by the user (2026-12-14).
- A stopped server has no published port in Docker's list, so its local link disappears while it is
  stopped (read the port from the container's settings instead).

## Decisions
- EF Core only. The SQL query mode (called `RawSql` until 2026-12-10, still accepted) runs hand-written SQL through `FromSqlRaw`/`ExecuteSqlRaw`
  so the teacher can copy each query straight into a DB tool (see docs/COURSE-NOTES.md).
- EF Core migrations own the schema, one migration set per provider.
- Query mode is a single global setting read at startup.
- Repositories use `IDbContextFactory` (one short-lived context per operation; Blazor Server circuits are long-lived).
- MySQL provider: Oracle `MySql.EntityFrameworkCore` 10.x, because Pomelo has no EF Core 10 release.
- MySQL tests are opt-in (Xunit.SkippableFact) so `dotnet test` works without Docker.
- No HTTPS redirection in the app: TLS ends at the Cloudflare Tunnel.
- `IInstanceController` lives in Core; the Docker project is added when Docker control is built.
- Repo home: https://github.com/RydenDevelopment/foundryvtt-planetarium, public, created 2026-12-07. Default branch `develop`; `main` gets the first release.
- Foundry stack: pinned to an exact image tag (14.371, Nov 2026 security release); upgrades are deliberate.
  Production publishes no ports (Cloudflare Tunnel); `compose.local.yaml` is for local testing only.
  Secrets go in per-instance JSON files mounted as the image's config.json, never in env vars or Git.
- License: MIT (2026-12-07). Chosen so future paid modules can stay closed-source next to an open core.
- UI (2026-12-10): left sidebar menu with Overview, the instances page, Backups, Vault (licences and keys),
  Event log and Settings; unbuilt pages show a short "coming soon" note. Themed names only where they
  can't be confused with Foundry terms: "System" is dropped for instances (clashes with Foundry's game
  systems). Kept as "Systems" for now (user, 2026-12-10), with the subtitle "Foundry servers" and the
  world's column always labelled "Game system"; revisit if it proves unclear (Realm or Station were the
  candidates; Cluster was rejected because it means several machines in IT). Instances are table rows that expand to show their worlds (an
  instance holds several worlds, each with its own game system), with search, sorting and paging.
  Themes: dark by default unless the OS asks for light; light now; fantasy and sci-fi in a later part.
  The chosen theme is stored in the settings table (same on every device).
- Systems page after the user's manual test (2026-12-10):
  - Foundry version is read-only: taken from the container (Foundry's answer, else the image) and the
    stored value is updated on every refresh (`FoundryOverview`).
  - Hostname and the local URL (`http://<address Planetarium is opened on>:<published port>`) are both
    links; neither shown means "no hostname or published port".
  - No made-up values: what isn't read yet (worlds, world count, launch world, rotating mode) shows as
    "not read yet" / "comes in a later part", never 0 or a default. Test stand-ins answer like a fresh
    Foundry install.
  - Statuses: Stopped, Starting (container up, Foundry not answering), Running, and In session only
    while users are connected to a world (Foundry's `users` count). A GM alone counts as in session
    (user's choice, 2026-12-10).
  - The container name is internal: not shown or editable. Registering only adopts a found container,
    and is temporary: once Planetarium creates servers itself, that happens behind the scenes and the
    Register flow goes away.
- Running instances (2026-12-10): Foundry containers are recognised by image (`felddy/foundryvtt`) plus
  the `planetarium.managed` label; Docker is reached with `Docker.DotNet.Enhanced` (the maintained fork;
  the original `Docker.DotNet` has had no release since 2023); live status refreshes every 15 s; the
  first part includes start/stop/restart.
- Generic repository (2026-12-10, user's idea): shared CRUD in `IRepository<TEntity, TKey>`, entity-specific
  repositories extend it. No "get all": `GetPageAsync` with a default and a maximum page size. The Sql mode
  keeps hand-written SQL per table; only the C# plumbing is generic. CRUD-only entities page by key.
- Ship complete parts (2026-12-10): each feature branch delivers something usable end to end (data, UI,
  docs), rather than building layers separately.
- Workflow (2026-12-07): small logical commits with Conventional Commits, every branch into `develop` through a PR
  with merge commits; the user merges. Written down in CONTRIBUTING.md and in the global ~/.claude/CLAUDE.md.
- README lists v1 (MVP) features only, marked as in development; later features get one short "Coming later" paragraph until built.
- When a feature ships or setup changes, update README features and INSTALLATION.md in the same branch.
- Deployment (2026-12-07): users run one base compose file (`deploy/compose.yaml`). Planetarium creates and
  removes Foundry containers and `cloudflared` through the Docker API and never edits compose files
  (editing and restarting compose was judged too fragile). Its containers carry `planetarium.*` labels.
- Docker access only through tecnativa/docker-socket-proxy on an internal network. The UI stays private,
  because those permissions can still start any image.
- The base stack owns the `foundry` network (fixed name); the test stack joins it as external.
- Install must stay "download compose.yaml, `docker compose up -d`": no `.env`, no host folders, no repo.
  So no shared host data folder (it needed a manual mkdir and clashed on ownership: Planetarium UID 1654,
  Foundry UID 1000); instances use named volumes, backups run in helper containers.
- The quick setup needs the published ghcr.io image, so image publishing is a prerequisite for real users.
- INSTALLATION.md is written for users: facts on how to run it, quick setup first, no project reasoning.
  Development setup lives in CONTRIBUTING.md; design reasoning in deploy/README.md and here.
- Cloudflare Tunnel becomes a Planetarium setting (token), not a compose profile, once built.
