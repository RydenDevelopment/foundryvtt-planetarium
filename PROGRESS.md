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

## In progress
- Nothing.

## Next step
Pick the next increment (start a new `feature/<name>` branch from `develop`), e.g.:
- Instances view: list/add/edit Systems in the UI using the existing repositories.
- `Planetarium.Docker` project with `DockerController` via docker-socket-proxy.
- Server-side roadmap steps 1-4 (inventory, compose stack for the Foundry instances, dev instance, stopgap backups).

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
- License: MIT (2026-12-07). Chosen so future paid modules can stay closed-source next to an open core.
- Workflow (2026-12-07): small logical commits with Conventional Commits, every branch into `develop` through a PR
  with merge commits; the user merges. Written down in CONTRIBUTING.md and in the global ~/.claude/CLAUDE.md.
- README lists v1 (MVP) features only, marked as in development; later features get one short "Coming later" paragraph until built.
- When a feature ships or setup changes, update README features and INSTALLATION.md in the same branch.
