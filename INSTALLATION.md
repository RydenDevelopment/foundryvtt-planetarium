# Installation

- [Quick setup](#quick-setup): running in a few minutes with the default settings.
- [Custom setup](#custom-setup): port, version and time zone.
- [Troubleshooting](#troubleshooting)

Building from source and running the tests are covered in [CONTRIBUTING.md](CONTRIBUTING.md#development-setup).

> **Early preview.** Planetarium finds and controls your existing Foundry containers. Creating new
> servers is a preview; backups and the tunnel come in later versions.
> See the [releases](https://github.com/RydenDevelopment/foundryvtt-planetarium/releases) for what each version adds.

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

**3. Open <http://localhost:31000>.** The home page says **Connected** when everything is running.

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
| `PLANETARIUM_PORT` | `127.0.0.1:31000` | Where the web interface is available. The default only allows this computer. |
| `PLANETARIUM_TAG` | `latest` | Planetarium version to run, e.g. `0.6.0` |
| `TZ` | `UTC` | Time zone, e.g. `Europe/Stockholm` |
| `MYSQL_APP_PASSWORD` | `planetarium-app` | Password of `planetarium_app`, the database user Planetarium runs as. Set it before the first start (see [Database users](#database-users)). No quotes. |
| `MYSQL_PASSWORD` | `planetarium` | Password of `planetarium_migrator`, the database user that updates the tables. Set it before the first start. No quotes. |

Example `.env`:

```
PLANETARIUM_PORT=31000
TZ=Europe/Stockholm
```

### Open the web interface to your network

By default only the computer running Planetarium can open it. To reach it from other computers on
your network, set `PLANETARIUM_PORT=31000` and open `http://<server-address>:31000`.

Never make the web interface reachable from the internet: it controls Docker on your server. To use
it from elsewhere, connect through a VPN or an SSH tunnel, or protect it with Cloudflare Access.

### Remote access for players

Players reach your Foundry servers through a [Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/),
so you don't need to open any ports on your router. You turn it on in Planetarium's settings with a
tunnel token from your Cloudflare account. *(Coming soon.)*

### Your Foundry servers

Planetarium lists every Foundry container on the Docker host as a **System** you can register:

- containers from the [felddy/foundryvtt](https://github.com/felddy/foundryvtt-docker) image, and
- containers with the label `planetarium.managed=true` (for other images).

To show a server's running world, game system and players, Planetarium asks Foundry itself
(`/api/status`). For that the container must be on the `foundry` network:

```yaml
services:
  my-foundry:
    image: felddy/foundryvtt:14.371
    networks: [foundry]
networks:
  foundry:
    external: true
    name: foundry
```

Each system links to its hostname (if set) and to its local address: the address you open
Planetarium on, with the port the container publishes for Foundry (for example `ports: ["30000:30000"]`).

Planetarium only reads `FOUNDRY_HOSTNAME` and `FOUNDRY_WORLD` from a container's settings, never its
passwords. Archiving a system stops its server and moves it to the Archived list, keeping its data, so
it can be restored. **Delete permanently** (in the Archived list) removes the container and its data
volume, and only works for servers Planetarium created; others are marked "Not managed by Planetarium"
and are left alone.

### Creating Foundry servers (preview)

**New system** on the Systems page creates a Foundry server: it pulls the `felddy/foundryvtt` image
for the version you pick, gives the server its own data volume and the first free port from 30000
(open on your network), and starts it. Foundry then downloads and installs itself, which takes
about a minute. Open it, accept Foundry's licence agreement and log in with the admin key.

The foundryvtt.com login is set under **Vault > Foundry account**; the licence and admin key are picked
per system in New system. To preselect the test stack's Foundry version, run Planetarium with:

```bash
cd deploy
docker compose -f compose.yaml -f testing/planetarium.yaml --env-file testing/.env up -d
```

| Setting | What it does |
|---|---|
| `Foundry__DefaultVersion` | Version preselected in New system (the test stack's `FOUNDRY_IMAGE_TAG`) |
| `Foundry__FirstPort` | First port tried for a new server (default 30000) |

Without a saved login, paste a timed download URL from foundryvtt.com in the form instead.

### Course demo data (temporary)

For the database course presentation, **Settings > Course demo data** loads example data into every
table: six systems with worlds, licences, three months of backups, jobs, events and alerts
(`course-project/sql/seed.sql`). It sits next to your real systems and **Remove demo data** deletes only the
demo rows (`course-project/sql/seed-remove.sql`). Demo systems have no Foundry server, so they show as
"No container". Load it to try the Event log and its reports. This section is removed after the course.

### Database users

Planetarium uses two MySQL users, so the web interface can never change or drop tables:

| User | May | Used for |
|---|---|---|
| `planetarium_app` | read, add, change and delete rows | everything Planetarium does |
| `planetarium_migrator` | everything in the `planetarium` database | updating the tables when Planetarium starts after an update |

Both are created on the first start. The database is only reachable from Planetarium, but you can
still pick your own passwords: set `MYSQL_APP_PASSWORD` and `MYSQL_PASSWORD` in `.env` **before** the
first start. Changing them later in `.env` doesn't change them in MySQL.

**Upgrading from 0.1.0**, which had one user called `planetarium`. Do this *before* you download the
new `compose.yaml`, because MySQL's root password is only in the log of the container you have now:

1. Find the root password: `docker compose logs mysql | grep "GENERATED ROOT PASSWORD"`
2. Open MySQL as root: `docker compose exec mysql mysql -uroot -p` and paste the password.
3. Rename the old user and add the app user (use your `MYSQL_APP_PASSWORD` if you set one):
   ```sql
   RENAME USER 'planetarium'@'%' TO 'planetarium_migrator'@'%';
   CREATE USER 'planetarium_app'@'%' IDENTIFIED BY 'planetarium-app';
   GRANT SELECT, INSERT, UPDATE, DELETE ON planetarium.* TO 'planetarium_app'@'%';
   ```
4. Download the new `compose.yaml` and run `docker compose pull && docker compose up -d`.

If you can't find the root password, keep the single user for now by adding this to `.env` (use your
`MYSQL_PASSWORD` in both places if you set one):

```
MYSQL_APP_USER=planetarium
MYSQL_MIGRATOR_USER=planetarium
MYSQL_APP_PASSWORD=planetarium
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

Data is kept in Docker volumes: Planetarium's own, and one per Foundry server.

Planetarium's own volume (`planetarium-data`, at `/app/data`) holds the key ring (`keys/`) that encrypts
the Vault. **Back it up together with the database**: a database restored without the same key ring can't
read its licence keys, admin keys or foundryvtt.com login, and the Vault asks for them to be set again.

## Troubleshooting

| Problem | Fix |
|---|---|
| The page doesn't load | Check that all three containers are running: `docker compose ps`. Then read the logs: `docker compose logs planetarium`. |
| Overview says **The database can't be reached** | The database isn't reachable. Check that `docker compose ps` shows `mysql` as healthy, and read its logs: `docker compose logs mysql`. |
| Systems says **Docker can't be reached** | Check that `docker-proxy` is running: `docker compose ps`. |
| A system stays **Starting** | Docker runs the container, but Foundry doesn't answer. It may still be starting, or the container isn't on the `foundry` network. |
| `port is already allocated` | Something else is using port 31000. Set another port, e.g. `PLANETARIUM_PORT=127.0.0.1:31001`. |
| `manifest unknown` when pulling | The version in `PLANETARIUM_TAG` doesn't exist. Use one from the [releases](https://github.com/RydenDevelopment/foundryvtt-planetarium/releases), or remove the setting to get the latest. |
| Changed settings have no effect | Run `docker compose up -d` after editing `.env`. |
| Logs say **Access denied for user 'planetarium_app'** after an update | The database is from 0.1.0 and has no `planetarium_app` user yet. See [Database users](#database-users). |
