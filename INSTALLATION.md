# Installation

How to run FoundryVTT Planetarium, configure it, and develop on it.

> **Early development.** Planetarium currently runs as a web app with its database, but does not
> manage Foundry servers yet. The production setup (Planetarium next to your Foundry containers,
> behind a Cloudflare Tunnel) will be documented here once that part is built.
> See [PROGRESS.md](PROGRESS.md) for the current state.

## Contents
- [Requirements](#requirements)
- [Option 1: Run everything in Docker](#option-1-run-everything-in-docker)
- [Option 2: Run from source](#option-2-run-from-source)
- [Configuration](#configuration)
- [Database](#database)
- [Running the tests](#running-the-tests)
- [Foundry VTT stack](#foundry-vtt-stack)
- [Troubleshooting](#troubleshooting)

## Requirements

| What | Version | Needed for |
|---|---|---|
| [Docker](https://docs.docker.com/get-docker/) with Docker Compose v2 | recent | Running MySQL and the Planetarium container |
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0 | Running from source and running the tests |
| Git | any | Getting the code |

Planetarium runs on Linux and Windows. Docker Desktop works on Windows and macOS.

Get the code:

```bash
git clone https://github.com/RydenDevelopment/foundryvtt-planetarium.git
cd foundryvtt-planetarium
```

## Option 1: Run everything in Docker

This starts MySQL and Planetarium as containers. No .NET SDK needed.

1. Create your `.env` file from the example and change the passwords:

   ```bash
   cp .env.example .env              # Linux / macOS
   Copy-Item .env.example .env       # Windows PowerShell
   ```

2. Build and start the stack:

   ```bash
   docker compose -f compose.dev.yaml --profile app up -d --build
   ```

3. Open <http://localhost:8080>. The home page should say **Connected**.

Planetarium waits until MySQL is healthy and creates its tables on first start.

Stop the stack with `docker compose -f compose.dev.yaml --profile app down`.
Your data stays in the Docker volumes `mysql-data` and `planetarium-data`. Add `-v` to delete them too.

Both ports are bound to `127.0.0.1` only, so they are not reachable from other machines.

## Option 2: Run from source

For development. MySQL runs in Docker, Planetarium runs on your machine.

1. Create `.env` as in Option 1.
2. Start MySQL only:

   ```bash
   docker compose -f compose.dev.yaml up -d
   ```

3. Run Planetarium:

   ```bash
   dotnet run --project src/Planetarium.Web
   ```

4. Open <http://localhost:5119>.

The development settings in `src/Planetarium.Web/appsettings.Development.json` connect to
`localhost:3306` with user `planetarium` and password `planetarium-dev`, the defaults in
`.env.example`. If you changed `MYSQL_PASSWORD`, override the connection string (see below).

### Without MySQL

To try Planetarium without Docker, use SQLite. The database file is created in
`src/Planetarium.Web/data/`.

```bash
Storage__Provider=Sqlite dotnet run --project src/Planetarium.Web      # Linux / macOS
```
```powershell
$env:Storage__Provider = "Sqlite"; dotnet run --project src/Planetarium.Web   # Windows PowerShell
```

## Configuration

Settings come from `src/Planetarium.Web/appsettings.json`, then `appsettings.<Environment>.json`,
then environment variables. In environment variables, `:` becomes `__` (two underscores),
for example `Storage:Provider` is set with `Storage__Provider`.

### Storage

| Setting | Values | Default | Meaning |
|---|---|---|---|
| `Storage:Provider` | `MySql`, `Sqlite` | `MySql` | Which database to use |
| `Storage:QueryMode` | `RawSql`, `Linq` | `RawSql` | How the app queries the database: hand-written SQL or EF Core LINQ. Both give the same results. |
| `Storage:MigrateOnStartup` | `true`, `false` | `true` | Create or update the database tables when the app starts |
| `ConnectionStrings:MySql` | connection string | empty (set in Development) | Used when the provider is `MySql` |
| `ConnectionStrings:Sqlite` | connection string | `Data Source=data/planetarium.db` | Used when the provider is `Sqlite` |

These are read once at startup. Restart Planetarium after changing them.

MySQL connection string format:

```
server=localhost;port=3306;database=planetarium;user=planetarium;password=YOUR_PASSWORD
```

> MySQL and the `RawSql` mode are there for a course the author is taking. SQLite with LINQ
> will become the default afterwards, and the MySQL option may be removed.

### `.env` variables (Docker Compose)

| Variable | Default | Meaning |
|---|---|---|
| `MYSQL_ROOT_PASSWORD` | `change-me-root` | MySQL root password. Change it. |
| `MYSQL_DATABASE` | `planetarium` | Database name |
| `MYSQL_USER` | `planetarium` | Database user for Planetarium |
| `MYSQL_PASSWORD` | `planetarium-dev` | Password for that user. Change it outside development. |
| `MYSQL_PORT` | `3306` | Port MySQL is published on, on `127.0.0.1` |
| `STORAGE_PROVIDER` | `MySql` | Passed to the container as `Storage__Provider` |
| `STORAGE_QUERYMODE` | `RawSql` | Passed to the container as `Storage__QueryMode` |

`.env` holds secrets. It is ignored by Git; never commit it.

MySQL reads the passwords only when it creates its data volume. To change them later, change
them in MySQL as well, or remove the volume (`docker compose -f compose.dev.yaml down -v`, which
deletes the data).

### Container image

The `Dockerfile` builds a small runtime image that:
- listens on port `8080` (plain HTTP; put TLS in front of it, e.g. a Cloudflare Tunnel),
- runs as a non-root user,
- keeps its own data in `/app/data` (mount a volume there; the SQLite database lives here).

```bash
docker build -t foundryvtt-planetarium .
docker run -d -p 127.0.0.1:8080:8080 -v planetarium-data:/app/data \
  -e Storage__Provider=Sqlite foundryvtt-planetarium
```

## Database

Planetarium creates and updates its own tables when it starts (`Storage:MigrateOnStartup`).

To look at the data, connect any MySQL client (MySQL Workbench, DBeaver, the `mysql` command)
to `127.0.0.1:3306`, database `planetarium`, with the user and password from `.env`.
[docs/COURSE-NOTES.md](docs/COURSE-NOTES.md) explains where each SQL query is and how to run it
by hand. The full schema is in [docs/sql/](docs/sql/).

### Changing the schema (developers)

Migrations are kept separately for MySQL and SQLite. After changing the model, add one for each:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/Planetarium.Data --context MySqlPlanetariumDbContext --output-dir Migrations/MySql
dotnet ef migrations add <Name> --project src/Planetarium.Data --context SqlitePlanetariumDbContext --output-dir Migrations/Sqlite
```

## Running the tests

```bash
dotnet test
```

This runs the repository tests on an in-memory SQLite database, in both query modes.
The MySQL tests are skipped unless you point them at a MySQL server. They need a user that may
create and drop databases; each test creates its own `planetarium_test_*` database and removes it.

```bash
PLANETARIUM_TEST_MYSQL="server=localhost;port=3306;user=root;password=YOUR_ROOT_PASSWORD" dotnet test
```
```powershell
$env:PLANETARIUM_TEST_MYSQL = "server=localhost;port=3306;user=root;password=YOUR_ROOT_PASSWORD"; dotnet test
```

## Foundry VTT stack

The Foundry servers that Planetarium will manage run in their own Compose stack in
[`deploy/`](deploy/), using the felddy/foundryvtt image pinned to Foundry 14.371.
See [deploy/README.md](deploy/README.md) for setup, local testing, Cloudflare Tunnel and adding instances.

## Troubleshooting

| Problem | Fix |
|---|---|
| Home page says **Not connected** | Check MySQL is running (`docker compose -f compose.dev.yaml ps`) and that the password in the connection string matches `MYSQL_PASSWORD`. |
| App stops at startup with a database error | Same as above: with `MigrateOnStartup` on, Planetarium needs the database at startup. |
| `port is already allocated` for 3306 | Another MySQL is running. Set `MYSQL_PORT=3307` in `.env` and use `port=3307` in the connection string. |
| Changed `.env` passwords have no effect | MySQL only reads them on first start. See the `.env` section above. |
| `dotnet ef` not found | Run `dotnet tool restore` in the repository root. |
