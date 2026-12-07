# Foundry VTT test stack

A hand-written Docker Compose stack that runs Foundry VTT instances (Systems, in Planetarium
terms), one container per instance, each with its own data volume, secrets and licence. It uses
the [felddy/foundryvtt](https://github.com/felddy/foundryvtt-docker) image.

**What it's for:** testing Planetarium against real Foundry instances, and running Foundry by hand
before Planetarium can. In normal use Planetarium creates, changes and removes Foundry instances
itself through the Docker API; the base stack in [`deploy/`](../README.md) only starts Planetarium
and its helpers. This test stack mirrors the settings Planetarium uses, so it doubles as a
readable reference.

## Files

| File | Committed | Purpose |
|---|---|---|
| `compose.yaml` | yes | The stack: one service per instance, plus `cloudflared` (optional) |
| `compose.local.yaml` | yes | Local testing: publishes instances on `127.0.0.1` without HTTPS settings |
| `.env.example` → `.env` | example only | Image version, timezone, hostnames, Cloudflare token |
| `secrets/instance.example.json` → `secrets/<service>.json` | example only | Foundry login, licence key and admin key for one instance |
| `instances/instance.example.env` → `instances/<service>.env` | example only | Optional per-instance settings: timed download URL, world to auto-launch |

Real `.env`, secrets and instance files are ignored by Git. Never commit them.

## Set up

Run these from the `deploy/testing/` folder.

1. Create the settings file:

   ```bash
   cp .env.example .env              # Linux / macOS
   Copy-Item .env.example .env       # Windows PowerShell
   ```

2. Create a secrets file for each instance (the stack starts with `dev`):

   ```bash
   cp secrets/instance.example.json secrets/dev.json
   ```

   Fill in:

   | Key | Value |
   |---|---|
   | `foundry_username`, `foundry_password` | Your foundryvtt.com login. The container uses it to download Foundry. |
   | `foundry_license_key` | The licence for this instance. Without it, the image picks one of your licences at random. |
   | `foundry_admin_key` | Admin password for the Foundry setup screen. |

   Generate an admin key:

   ```bash
   openssl rand -base64 24                                   # Linux / macOS
   ```
   ```powershell
   -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
   ```

   **Not storing your Foundry password?** Leave `foundry_username` and `foundry_password` out
   and set `FOUNDRY_RELEASE_URL` in `instances/dev.env` instead (copy it from
   `instances/instance.example.env`). Get the URL from your foundryvtt.com profile:
   *Purchased Licenses*, operating system *Node.js*, *Timed URL*. It expires quickly, so start
   the container right after setting it. Foundry is cached in the volume afterwards.

## Run locally

```bash
docker compose -f compose.yaml -f compose.local.yaml up -d
docker compose logs -f dev
```

The first start downloads Foundry (about a minute). Then open <http://localhost:30000>:

1. Accept Foundry's licence agreement. Planetarium never accepts it for you.
2. Log in to the setup screen with the `foundry_admin_key` from your secrets file.

Stop with `docker compose -f compose.yaml -f compose.local.yaml down`. The data stays in the
`foundry_dev-data` volume; `down -v` deletes it.

## Run behind Cloudflare Tunnel (manual)

Planetarium will start and configure `cloudflared` itself once its Cloudflare setting exists.
Until then this stack can run it by hand. Nothing is published on the host: the `cloudflared` container connects out to
Cloudflare and forwards each public hostname to its instance over the internal `foundry` network.

1. In the Cloudflare dashboard (Zero Trust → Networks → Tunnels), create a tunnel and copy its token
   into `CLOUDFLARE_TUNNEL_TOKEN` in `.env`.
2. Add a public hostname per instance, pointing at `http://<service>:30000`,
   e.g. `dev.example.com` → `http://dev:30000`.
3. Set each instance's hostname in `.env` (`DEV_HOSTNAME=dev.example.com`).
4. Start the stack with the tunnel:

   ```bash
   docker compose --profile tunnel up -d
   ```

> Migrating an existing Foundry server into this stack is a separate step: take an inventory and
> a full backup first, and keep the old install untouched until the new one is verified.

## Add an instance

Copy the `dev` service in `compose.yaml` and rename everything that belongs to it, e.g. for `strahd`:

| In `dev` | In `strahd` |
|---|---|
| service name `dev` | `strahd` |
| `hostname: foundry-dev` | `hostname: foundry-strahd` |
| `DEV_HOSTNAME` (and add it to `.env`) | `STRAHD_HOSTNAME` |
| `instances/dev.env` | `instances/strahd.env` |
| volume `dev-data` (and under `volumes:`) | `strahd-data` |
| secret `dev-config` → `secrets/dev.json` (and under `secrets:`) | `strahd-config` → `secrets/strahd.json` |

Every instance that players use **at the same time** needs its own licence key.

## Upgrade Foundry

The in-app update button is disabled in this image. To upgrade:

1. Back up the instance's volume first. Major upgrades migrate worlds and cannot be undone.
2. Change `FOUNDRY_IMAGE_TAG` in `.env`.
3. `docker compose up -d` (with `-f compose.local.yaml` locally) to recreate the container.

Upgrade the `dev` instance first and test a copy of a real world there before upgrading the others.

## Good to know

- **One process per world.** Foundry's databases (LevelDB) can only be opened by one process.
  Never mount the same data volume into two running instances, not even read-only.
- **Stable hostnames.** Foundry binds its licence to the container hostname, so don't change `hostname:`.
- **File ownership.** Foundry runs as user `node` (UID/GID 1000) and owns everything in `/data`.
  Anything else that writes to an instance volume (later: Planetarium backups and restores) must
  keep that ownership.
- **Logs show your Foundry account name** (`Logging in as: ...`) when the container downloads Foundry.
  Keep that in mind before sharing logs.
- **Telemetry** is set to off (`FOUNDRY_TELEMETRY=false`). Set it to `true` if you want to share usage data with Foundry.
- All image settings are documented in the
  [felddy/foundryvtt README](https://github.com/felddy/foundryvtt-docker#readme).
