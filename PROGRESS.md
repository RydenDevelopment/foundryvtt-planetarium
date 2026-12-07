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

- Foundry stack in `deploy/` (felddy/foundryvtt:14.371): `dev` instance, per-instance secrets and
  settings files, local override on 127.0.0.1:30000, optional `cloudflared` (profile `tunnel`).
  Verified locally on 2026-12-07: login, download, install, licence key applied, server listening,
  `/` redirects to the licence agreement (accepting it is the user's step).
- GitHub environment `foundry-integration` holds FOUNDRY_USERNAME, FOUNDRY_PASSWORD and
  FOUNDRY_LICENSE_KEY, with the user as required reviewer. Values not yet proven by a workflow run.

## In progress
- `feature/foundry-compose`: Foundry stack done and verified locally; waiting for PR review.

## Next step
1. Build structure, agreed order: (a) CI build pipeline (GitHub Actions, Linux + Windows, MySQL
   service for the MySQL tests, plus a job that checks the `foundry-integration` secrets are set),
   then (b) container image publishing to ghcr.io on release tags.
2. Then pick the next increment, e.g.:
   - Instances view: list/add/edit Systems in the UI using the existing repositories.
   - `Planetarium.Docker` project with `DockerController` via docker-socket-proxy.
   - Server migration (roadmap 1-4): inventory and full backup of the Linux server, then move one
     instance into the `deploy/` stack. Check its Foundry version first: 14.371 migrates older worlds.
   - Settings page: store Foundry credentials, pick a version from a list (e.g. the felddy image
     tags on Docker Hub), direct download link as fallback.

## Decisions
- EF Core only. Raw SQL mode runs hand-written SQL through `FromSqlRaw`/`ExecuteSqlRaw`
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
- Workflow (2026-12-07): small logical commits with Conventional Commits, every branch into `develop` through a PR
  with merge commits; the user merges. Written down in CONTRIBUTING.md and in the global ~/.claude/CLAUDE.md.
- README lists v1 (MVP) features only, marked as in development; later features get one short "Coming later" paragraph until built.
- When a feature ships or setup changes, update README features and INSTALLATION.md in the same branch.
