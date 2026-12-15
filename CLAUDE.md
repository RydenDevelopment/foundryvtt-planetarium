# CLAUDE.md

FoundryVTT Planetarium: a self-hosted tool to monitor, clone and back up Foundry VTT instances.
Full scope: [docs/BRIEF.md](docs/BRIEF.md). Current state and next step: [PROGRESS.md](docs/PROGRESS.md).

## Start of every session
Read this file, `docs/BRIEF.md` and `docs/PROGRESS.md`, then continue from "Next step" in PROGRESS.md.

## How we work
- Build in small increments: skeleton first, then one feature at a time. Don't run ahead.
- Branches, commits and PRs: follow [CONTRIBUTING.md](CONTRIBUTING.md) (Git Flow, small logical
  commits, Conventional Commits, PRs into `develop` that the user merges).
- Git Flow: `main` (releases), `develop` (integration), work on `feature/<name>` branched from `develop`.
  The git-flow CLI is not installed; branches are made with plain git, `gitflow.*` config is set.
- Commit each logical step as it is done. No Claude co-author or "Generated with" lines.
- Keep PROGRESS.md current (done, in progress, exact next step, decisions).
- Keep README.md (features) and INSTALLATION.md (setup, config) in step with the code.
- Before anything risky (migrations, real instance data): write plan, state and backup location to PROGRESS.md first.
- "wrap up" = finish or safely stop the step, commit, update PROGRESS.md, stop.
- Destructive commands need approval; show `sudo` commands for the user to run.
- Foundry API questions: check the installed version's `resources/app/` source and the official API docs.
- GitHub: https://github.com/RydenDevelopment/foundryvtt-planetarium (public, default branch `develop`). Ask before pushing.

## Stack
- .NET 10, Blazor Web App (Interactive Server), EF Core 10, xUnit.
- MySQL via Oracle's `MySql.EntityFrameworkCore` (Pomelo has no EF Core 10 release); SQLite via `Microsoft.EntityFrameworkCore.Sqlite`.

## Layout
- `src/Planetarium.Core`: domain (`Instance`, `World`), repository interfaces, `IInstanceController`. No dependencies.
- `src/Planetarium.Data`: EF Core contexts, migrations, repositories, `AddPlanetariumData()`.
- `src/Planetarium.Web`: Blazor UI.
- `src/Planetarium.Docker`: Docker access (Docker.DotNet.Enhanced): finding Foundry containers, `/api/status`, `DockerController`.
- `tests/Planetarium.Data.Tests`: repository tests, run against both query modes on in-memory SQLite.
- `tests/Planetarium.Docker.Tests`: the container rules (recognising Foundry, version, hostname), no Docker needed.
- `course-project/`: the database course's documents and SQL scripts (reflection, data model, schema, seed); see its README.
- `deploy/`: base stack (Planetarium, MySQL, docker-socket-proxy). Planetarium manages Foundry containers
  through the Docker API and never edits compose files. `deploy/testing/`: hand-written Foundry test stack.
- Code uses plain names (`Instance`, `World`); themed terms (System, Atlas, Orbit, Eclipse) are UI-only.

## Storage (temporary course constraint)
A course requires MySQL and hand-written SQL. After the course: drop `QueryMode.Sql` and switch to SQLite.
- `Storage:Provider` = `MySql` | `Sqlite`; `Storage:QueryMode` = `Sql` | `Linq` (the 0.1.0 name `RawSql` is still accepted). Read once at startup.
- Hand-written SQL lives only in `src/Planetarium.Data/Repositories/Sql/Queries/<Table>.cs` (class `<Table>Queries`) as C# raw string literals.
  Rules: `@PascalCase` parameters, a `// SET @Param = ...;` comment above each query, snake_case
  identifiers, no backticks, and SQL that runs on both MySQL and SQLite. Provider-specific SQL goes in `ISqlDialect`.
- Repositories: `IRepository<TEntity, TKey>` holds the shared CRUD (`GetById`, `GetPage`, `Add`, `Update`,
  `Delete`; no "get all": pages are capped at `Paging.MaxPageSize`). Generic implementations:
  `LinqRepository<TEntity, TKey>` (open generic) and `SqlRepository<TEntity, TKey, TQueries>`.
  A CRUD-only entity needs only `Queries/<Table>.cs` implementing `ITableQueries` (pages ordered by key)
  plus one DI line for the Sql mode. An entity with more needs `I<Entity>Repository : IRepository<...>`
  and a Sql and Linq class extending the generic ones.
- The Sql mode fills each `@Name` from the entity property with that name; `CreatedUtc` is set on insert
  only, `UpdatedUtc` on every insert and update (`Repositories/Timestamps.cs`).
- Every repository change needs both implementations (Sql + Linq); the shared tests in
  `RepositoryTestBase` must pass for both.
- Schema changes: edit `PlanetariumDbContext`, then add a migration for each provider:
  ```
  dotnet ef migrations add <Name> --project src/Planetarium.Data --context MySqlPlanetariumDbContext --output-dir Migrations/MySql
  dotnet ef migrations add <Name> --project src/Planetarium.Data --context SqlitePlanetariumDbContext --output-dir Migrations/Sqlite
  ```
  and refresh `course-project/sql/*-schema.sql` with `dotnet ef migrations script`.

## Commands
- Build: `dotnet build`  Test: `dotnet test` (SQLite only; MySQL tests are skipped)
- MySQL tests too: set `PLANETARIUM_TEST_MYSQL=server=localhost;port=3306;user=root;password=<MYSQL_ROOT_PASSWORD>` first.
  Each test creates and drops its own `planetarium_test_*` database (`MySqlPrivilegeTests` also a `pt_app_*` user).
- MySQL users: the app runs as `planetarium_app` (rows only); migrations use `ConnectionStrings:MySqlMigrations`
  (`planetarium_migrator`). Anything the app does at runtime must work with SELECT/INSERT/UPDATE/DELETE only.
- MySQL for dev: copy `.env.example` to `.env`, then `docker compose -f compose.dev.yaml up -d`
- Run: `dotnet run --project src/Planetarium.Web` (http://localhost:5119). Without MySQL: set `Storage__Provider=Sqlite`.
