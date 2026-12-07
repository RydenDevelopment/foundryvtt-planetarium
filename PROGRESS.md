# Progress

## Done
- 2026-12-07: Repo initialised with Git Flow (`main`, `develop`, `feature/skeleton`).
- Solution skeleton: Core, Data, Web, Data.Tests on .NET 10.
- Data layer: `Instance` and `World` tables, MySQL + SQLite contexts with their own migrations,
  RawSql and Linq repositories behind `Storage:QueryMode`. 18 tests pass (9 per mode, on SQLite).
- Minimal Blazor shell: home page shows provider, query mode and database status.
  Smoke-tested on SQLite.
- Dockerfile and `compose.dev.yaml` (MySQL 8.4, optional `app` profile). Compose file validates.
- Docs: CLAUDE.md, docs/BRIEF.md, docs/COURSE-NOTES.md, docs/sql schema scripts, REFLECTION.md template.

## In progress
- `feature/skeleton`: ready to merge into `develop`.

## Not verified yet
- Running against MySQL (Docker Desktop was not running). Start Docker, run
  `docker compose -f compose.dev.yaml up -d`, then `dotnet run --project src/Planetarium.Web`
  and check the home page says "Connected".
- `docker build .` (same reason).

## Next step
1. Verify on MySQL (above), then merge `feature/skeleton` into `develop`.
2. Pick the next increment, e.g. one of:
   - Instances view (list/add/edit Systems) using the existing repositories.
   - `Planetarium.Docker` project with `DockerController` via docker-socket-proxy.
   - Server-side work from the roadmap (inventory, compose stack for Foundry instances).

## Decisions
- EF Core only. Raw SQL mode runs hand-written SQL through `FromSqlRaw`/`ExecuteSqlRaw`
  so the teacher can copy each query straight into a DB tool (see docs/COURSE-NOTES.md).
- EF Core migrations own the schema, one migration set per provider.
- Query mode is a single global setting read at startup.
- Repositories use `IDbContextFactory` (one short-lived context per operation; Blazor Server circuits are long-lived).
- MySQL provider: Oracle `MySql.EntityFrameworkCore` 10.x, because Pomelo has no EF Core 10 release.
- No HTTPS redirection in the app: TLS ends at the Cloudflare Tunnel.
- `IInstanceController` lives in Core; the Docker project is added when Docker control is built.
- Repo home: `RydenDevelopment/foundryvtt-planetarium`.
