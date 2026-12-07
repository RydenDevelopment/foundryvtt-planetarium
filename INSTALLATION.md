# Installation

- [Quick setup](#quick-setup): running in a few minutes with the default settings.
- [Custom setup](#custom-setup): ports, time zone, database password and other options.
- [Troubleshooting](#troubleshooting)

Building from source and running the tests are covered in [CONTRIBUTING.md](CONTRIBUTING.md#development-setup).

> **Early development.** The Planetarium image is published with the first release. Until then,
> [build it from source](CONTRIBUTING.md#run-the-full-stack-from-source).

## Quick setup

You need [Docker](https://docs.docker.com/get-docker/) with Docker Compose. A Linux server is
recommended. Docker Desktop on Windows or macOS works too.

**1. Download the compose file** into a new, empty folder:

```bash
mkdir planetarium && cd planetarium
curl -fsSLO https://raw.githubusercontent.com/RydenDevelopment/foundryvtt-planetarium/main/deploy/compose.yaml
```
```powershell
mkdir planetarium; cd planetarium
Invoke-WebRequest https://raw.githubusercontent.com/RydenDevelopment/foundryvtt-planetarium/main/deploy/compose.yaml -OutFile compose.yaml
```

**2. Start Planetarium:**

```bash
docker compose up -d
```

Docker downloads the images and starts them. The first start takes a minute.

**3. Open <http://localhost:8080>.** The home page says **Connected** when everything is running.

From here on, everything is set up in Planetarium itself.

### Everyday commands

Run these in the folder with `compose.yaml`:

| To | Run |
|---|---|
| See what's running | `docker compose ps` |
| Read the logs | `docker compose logs -f planetarium` |
| Update to the latest version | `docker compose pull && docker compose up -d` |
| Stop Planetarium | `docker compose down` |
| Remove Planetarium and its database | `docker compose down -v` |

Stopping Planetarium does not stop your Foundry servers. They keep running on their own.

## Custom setup

### Settings

To change a default, create a file called `.env` next to `compose.yaml`
([example](deploy/.env.example)) and run `docker compose up -d` again.

| Variable | Default | What it does |
|---|---|---|
| `PLANETARIUM_PORT` | `127.0.0.1:8080` | Where the web interface is available. The default only allows this computer. |
| `PLANETARIUM_TAG` | `latest` | Planetarium version to run, e.g. `0.1.0` |
| `TZ` | `UTC` | Time zone, e.g. `Europe/Stockholm` |
| `MYSQL_PASSWORD` | `planetarium` | Database password. Set it **before the first start**: changing it later doesn't work (see below). |
| `STORAGE_QUERYMODE` | `RawSql` | How Planetarium queries its database: `RawSql` or `Linq`. Both give the same results. |

Example `.env`:

```
PLANETARIUM_PORT=8080
TZ=Europe/Stockholm
MYSQL_PASSWORD=a-long-random-password
```

### Open the web interface to your network

By default only the computer running Planetarium can open it. To reach it from other computers on
your network, set `PLANETARIUM_PORT=8080` and open `http://<server-address>:8080`.

Never make the web interface reachable from the internet: it controls Docker on your server. To use
it from elsewhere, connect through a VPN or an SSH tunnel, or protect it with Cloudflare Access.

### Remote access for players

Players reach your Foundry servers through a [Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/),
so you don't need to open any ports on your router. You turn it on in Planetarium's settings with a
tunnel token from your Cloudflare account. *(Coming soon.)*

### Database password

The database is only reachable by Planetarium, inside Docker. It is never available on your network,
so the default password is safe to keep.

MySQL stores the password when it first creates its database. To change it afterwards, remove the
database (`docker compose down -v`, which **deletes all Planetarium data**), set the new password and
start again.

To look at the data, open a MySQL prompt:

```bash
docker compose exec mysql mysql -u planetarium -p planetarium
```

### What gets installed

| Container | Purpose |
|---|---|
| `planetarium` | The web interface |
| `mysql` | Planetarium's database |
| `docker-proxy` | Gives Planetarium access to the parts of Docker it needs, and nothing else |

Planetarium creates one container per Foundry server (using the
[felddy/foundryvtt](https://github.com/felddy/foundryvtt-docker) image), and a `cloudflared`
container if you turn on the tunnel. They are connected through a Docker network called `foundry`.

Data is kept in Docker volumes: `planetarium_planetarium-data`, `planetarium_mysql-data`, and one
volume per Foundry server.

### Run without Compose

Planetarium can also run on its own with a built-in SQLite database. It can't manage Foundry
servers this way, because it has no access to Docker.

```bash
docker run -d -p 127.0.0.1:8080:8080 -v planetarium-data:/app/data \
  -e Storage__Provider=Sqlite ghcr.io/rydendevelopment/foundryvtt-planetarium:latest
```

The image listens on port `8080` (plain HTTP), runs as a non-root user and keeps its data in `/app/data`.

### All app settings

The compose file sets these for you. They can also be passed as environment variables, with `__`
(two underscores) in place of `:`, e.g. `Storage__Provider`.

| Setting | Values | Default | What it does |
|---|---|---|---|
| `Storage:Provider` | `MySql`, `Sqlite` | `MySql` | Which database to use |
| `Storage:QueryMode` | `RawSql`, `Linq` | `RawSql` | How the database is queried. Both give the same results. |
| `Storage:MigrateOnStartup` | `true`, `false` | `true` | Create or update the database tables at startup |
| `ConnectionStrings:MySql` | connection string | | Used with `MySql`, e.g. `server=mysql;port=3306;database=planetarium;user=planetarium;password=...` |
| `ConnectionStrings:Sqlite` | connection string | `Data Source=data/planetarium.db` | Used with `Sqlite` |
| `DOCKER_HOST` | Docker address | `tcp://docker-proxy:2375` | Where Planetarium reaches Docker |

Settings are read at startup. Restart Planetarium after changing them.

## Troubleshooting

| Problem | Fix |
|---|---|
| The page doesn't load | Check that all three containers are running: `docker compose ps`. Then read the logs: `docker compose logs planetarium`. |
| Home page says **Not connected** | The database isn't reachable. Check `docker compose ps` shows `mysql` as healthy. If you changed `MYSQL_PASSWORD` after the first start, see [Database password](#database-password). |
| `port is already allocated` | Something else is using port 8080. Set another port, e.g. `PLANETARIUM_PORT=127.0.0.1:8081`. |
| `manifest unknown` or `denied` when pulling | The image isn't published yet. [Build it from source](CONTRIBUTING.md#run-the-full-stack-from-source). |
| Changed settings have no effect | Run `docker compose up -d` after editing `.env`. |
