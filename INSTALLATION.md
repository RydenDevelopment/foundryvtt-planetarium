# Installation

How to install FoundryVTT Planetarium, how it manages your Foundry servers, and how to develop on it.

> **Early development.** The base stack installs and runs Planetarium with its database and Docker
> access, but Planetarium cannot create Foundry instances or start a Cloudflare Tunnel yet. Until it
> can, use the [test stack](#until-planetarium-manages-them) to run Foundry by hand.
> See [PROGRESS.md](PROGRESS.md) for the current state.

## Contents
- [How it fits together](#how-it-fits-together)
- [Requirements](#requirements)
- [Install](#install)
- [Manage Planetarium](#manage-planetarium)
- [Foundry instances](#foundry-instances)
- [Remote access (Cloudflare Tunnel)](#remote-access-cloudflare-tunnel)
- [Development](#development)
- [Configuration](#configuration)
- [Database](#database)
- [Running the tests](#running-the-tests)
- [Troubleshooting](#troubleshooting)

## How it fits together

You install one small Docker Compose stack, the **base stack** in [`deploy/`](deploy/). Everything
else is managed from Planetarium's web UI.

| Started by | What | Why |
|---|---|---|
| You, with `docker compose` | `planetarium` | The web app |
| | `mysql` | Planetarium's database |
| | `docker-proxy` | Limited access to the Docker API, so Planetarium never gets the raw Docker socket |
| Planetarium, through the Docker API | One `felddy/foundryvtt` container per Foundry instance (System) | Created, upgraded and removed from the UI *(coming)* |
| | `cloudflared` | Started when you turn on the Cloudflare setting *(coming)* |

Planetarium never edits the compose file. Instances it creates are ordinary containers with
`planetarium.*` labels, attached to the `foundry` network that the base stack owns.

```
            Docker host
 ┌──────────────────────────────────────────────────────────┐
 │  base stack (deploy/compose.yaml)                        │
 │   planetarium ── backend ── mysql                        │
 │        │  └───── admin ──── docker-proxy ── docker.sock  │
 │        │                                                 │
 │     foundry network                                      │
 │        ├── Foundry instance 1  ┐ created by Planetarium  │
 │        ├── Foundry instance 2  │                         │
 │        └── cloudflared         ┘ ── Cloudflare ── players│
 └──────────────────────────────────────────────────────────┘
```

## Requirements

| What | Version | Needed for |
|---|---|---|
| [Docker](https://docs.docker.com/get-docker/) with Docker Compose v2 | recent | Everything |
| Git | any | Getting the code |
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0 | Development and tests only |

The base stack is meant for a Linux server. Docker Desktop on Windows or macOS works for trying it out.

## Install

1. Get the code:

   ```bash
   git clone https://github.com/RydenDevelopment/foundryvtt-planetarium.git
   cd foundryvtt-planetarium/deploy
   ```

2. Create `deploy/.env` and change both MySQL passwords:

   ```bash
   cp .env.example .env              # Linux / macOS
   Copy-Item .env.example .env       # Windows PowerShell
   ```

   The variables are listed under [Configuration](#base-stack-env-deployenv).

3. Create the data folder (`PLANETARIUM_DATA_ROOT`, default `/srv/planetarium`). This is where
   Planetarium will keep instance data, secrets and backups:

   ```bash
   sudo mkdir -p /srv/planetarium
   ```

   > Folder ownership is not settled yet: Planetarium runs as UID 1654 and Foundry as UID 1000.
   > It will be documented here when Planetarium starts writing to this folder.

4. Start the stack. Until images are published on ghcr.io, `--build` builds Planetarium from this repository:

   ```bash
   docker compose up -d --build
   ```

5. Open <http://localhost:8080>. The home page should say **Connected**.

Planetarium waits until MySQL is healthy and creates its tables on first start.

## Manage Planetarium

Run these in `deploy/`.

| Task | Command |
|---|---|
| Status | `docker compose ps` |
| Logs | `docker compose logs -f planetarium` |
| Stop | `docker compose down` |
| Update | `git pull`, then `docker compose up -d --build` (later: `docker compose pull && docker compose up -d`) |
| Remove everything, including the database | `docker compose down -v` |

`down` stops only the base stack. Foundry containers that Planetarium created are not part of it
and keep running; stop them from Planetarium.

The web UI is published on `127.0.0.1:8080` only. Keep it private: through the Docker API it can
start containers on your host. To reach it from another machine, use an SSH tunnel or put it behind
Cloudflare Access, rather than publishing the port on all interfaces.

## Foundry instances

### Through Planetarium *(coming)*

You will add a System in the UI: name, Foundry version (picked from a list, or a direct download
link), port and licence. Planetarium then pulls the matching `felddy/foundryvtt` image and creates
the container. Your foundryvtt.com credentials are stored in a settings page.

### Until Planetarium manages them

The **test stack** in [`deploy/testing/`](deploy/testing/) runs Foundry instances by hand, with the
same settings Planetarium will use. Start the base stack first: the test stack joins its `foundry`
network. See [deploy/testing/README.md](deploy/testing/README.md) for secrets, local testing and
adding instances.

## Remote access (Cloudflare Tunnel)

Players reach Foundry through a Cloudflare Tunnel, so no ports need to be opened on your router and
TLS ends at Cloudflare.

*(Coming)* In Planetarium's settings you will turn the tunnel on and paste the tunnel token.
Planetarium then pulls and starts `cloudflared` on the `foundry` network. Until then the test stack
can run `cloudflared` by hand (see its README).

## Development

For working on Planetarium itself. MySQL runs in Docker from `compose.dev.yaml` in the repository root.

1. Create the root `.env` (development MySQL passwords):

   ```bash
   cp .env.example .env              # Linux / macOS
   Copy-Item .env.example .env       # Windows PowerShell
   ```

2. Start MySQL:

   ```bash
   docker compose -f compose.dev.yaml up -d
   ```

3. Run Planetarium and open <http://localhost:5119>:

   ```bash
   dotnet run --project src/Planetarium.Web
   ```

The development settings in `src/Planetarium.Web/appsettings.Development.json` connect to
`localhost:3306` with user `planetarium` and password `planetarium-dev`, the defaults in
`.env.example`. If you changed `MYSQL_PASSWORD`, override the connection string (see below).

To run the app as a container next to the development MySQL instead, add the `app` profile:
`docker compose -f compose.dev.yaml --profile app up -d --build` (also on <http://localhost:8080>,
so don't run it together with the base stack).

### Without MySQL

Use SQLite. The database file is created in `src/Planetarium.Web/data/`.

```bash
Storage__Provider=Sqlite dotnet run --project src/Planetarium.Web      # Linux / macOS
```
```powershell
$env:Storage__Provider = "Sqlite"; dotnet run --project src/Planetarium.Web   # Windows PowerShell
```

## Configuration

Settings come from `src/Planetarium.Web/appsettings.json`, then `appsettings.<Environment>.json`,
then environment variables. In environment variables, `:` becomes `__` (two underscores),
for example `Storage:Provider` is set with `Storage__Provider`. The base stack sets them for you
from `deploy/.env`.

### App settings

| Setting | Values | Default | Meaning |
|---|---|---|---|
| `Storage:Provider` | `MySql`, `Sqlite` | `MySql` | Which database to use |
| `Storage:QueryMode` | `RawSql`, `Linq` | `RawSql` | How the app queries the database: hand-written SQL or EF Core LINQ. Both give the same results. |
| `Storage:MigrateOnStartup` | `true`, `false` | `true` | Create or update the database tables when the app starts |
| `ConnectionStrings:MySql` | connection string | empty (set in Development) | Used when the provider is `MySql` |
| `ConnectionStrings:Sqlite` | connection string | `Data Source=data/planetarium.db` | Used when the provider is `Sqlite` |
| `Planetarium:DataRoot` | host path | `/srv/planetarium` in the base stack | Folder for instance data, secrets and backups *(used once instances are managed)* |
| `DOCKER_HOST` | Docker endpoint | `tcp://docker-proxy:2375` in the base stack | Where Planetarium reaches the Docker API |

These are read once at startup. Restart Planetarium after changing them.

MySQL connection string format:

```
server=localhost;port=3306;database=planetarium;user=planetarium;password=YOUR_PASSWORD
```

> MySQL and the `RawSql` mode are there for a course the author is taking. SQLite with LINQ
> will become the default afterwards, and the MySQL option may be removed.

### Base stack `.env` (`deploy/.env`)

| Variable | Default | Meaning |
|---|---|---|
| `PLANETARIUM_TAG` | `latest` | Planetarium image tag on ghcr.io |
| `PLANETARIUM_PORT` | `127.0.0.1:8080` | Where the web UI is published. Keep it on `127.0.0.1` or a LAN address. |
| `PLANETARIUM_DATA_ROOT` | `/srv/planetarium` | Host folder Planetarium manages. Mounted at the **same path** in the container, because Planetarium passes these paths to Docker. |
| `TZ` | `UTC` | Time zone |
| `STORAGE_PROVIDER` | `MySql` | Passed as `Storage__Provider` |
| `STORAGE_QUERYMODE` | `RawSql` | Passed as `Storage__QueryMode` |
| `MYSQL_ROOT_PASSWORD` | none (required) | MySQL root password |
| `MYSQL_DATABASE` | `planetarium` | Database name |
| `MYSQL_USER` | `planetarium` | Database user for Planetarium |
| `MYSQL_PASSWORD` | none (required) | Password for that user |

### Development `.env` (repository root)

| Variable | Default | Meaning |
|---|---|---|
| `MYSQL_ROOT_PASSWORD` | `change-me-root` | MySQL root password |
| `MYSQL_DATABASE` | `planetarium` | Database name |
| `MYSQL_USER` | `planetarium` | Database user for Planetarium |
| `MYSQL_PASSWORD` | `planetarium-dev` | Password for that user |
| `MYSQL_PORT` | `3306` | Port MySQL is published on, on `127.0.0.1` |
| `STORAGE_PROVIDER` | `MySql` | Passed to the `app` profile container as `Storage__Provider` |
| `STORAGE_QUERYMODE` | `RawSql` | Passed to the `app` profile container as `Storage__QueryMode` |

Both `.env` files hold secrets. They are ignored by Git; never commit them.

MySQL reads the passwords only when it creates its data volume. To change them later, change
them in MySQL as well, or remove the volume (`down -v`, which deletes the data).

### Container image

The `Dockerfile` builds a small runtime image that:
- listens on port `8080` (plain HTTP; put TLS in front of it, e.g. a Cloudflare Tunnel),
- runs as a non-root user (UID 1654),
- keeps its own data in `/app/data` (mount a volume there; the SQLite database lives here).

To run just the image, without the base stack:

```bash
docker build -t foundryvtt-planetarium .
docker run -d -p 127.0.0.1:8080:8080 -v planetarium-data:/app/data \
  -e Storage__Provider=Sqlite foundryvtt-planetarium
```

## Database

Planetarium creates and updates its own tables when it starts (`Storage:MigrateOnStartup`).

To look at the development data, connect any MySQL client (MySQL Workbench, DBeaver, the `mysql`
command) to `127.0.0.1:3306`, database `planetarium`, with the user and password from `.env`.
The base stack's MySQL is not published on the host; use
`docker compose exec mysql mysql -u planetarium -p planetarium` in `deploy/`.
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

## Troubleshooting

| Problem | Fix |
|---|---|
| Home page says **Not connected** | Check MySQL is running (`docker compose ps`) and that the password in the connection string matches `MYSQL_PASSWORD`. |
| App stops at startup with a database error | Same as above: with `MigrateOnStartup` on, Planetarium needs the database at startup. |
| `Set MYSQL_PASSWORD in .env` | You started the base stack without `deploy/.env`. Create it (Install, step 2). |
| `port is already allocated` for 8080 | Something else uses 8080, e.g. the `app` profile of `compose.dev.yaml`. Stop it, or set `PLANETARIUM_PORT=127.0.0.1:8081`. |
| `port is already allocated` for 3306 | Another MySQL is running. Set `MYSQL_PORT=3307` in the root `.env` and use `port=3307` in the connection string. |
| Test stack: `network foundry declared as external, but could not be found` | Start the base stack first, or run `docker network create foundry`. |
| Changed `.env` passwords have no effect | MySQL only reads them on first start. See the `.env` notes above. |
| `dotnet ef` not found | Run `dotnet tool restore` in the repository root. |
