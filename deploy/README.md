# Base stack

The Docker Compose stack you install: Planetarium, its MySQL database and a Docker socket proxy.
Installation steps are in [INSTALLATION.md](../INSTALLATION.md#install); this file explains the design.

| Folder | What |
|---|---|
| `deploy/` | Base stack. The only compose file a user runs. |
| [`deploy/testing/`](testing/README.md) | Hand-written Foundry test stack, for testing and for running Foundry before Planetarium can. |

## Planetarium manages instances, not the compose file

Planetarium creates, upgrades and removes Foundry containers (and `cloudflared`) itself through the
Docker API. It never edits `compose.yaml`. Each container it creates gets:

- the `felddy/foundryvtt:<version>` image, so the image tag is the Foundry version,
- a stable name and hostname (Foundry binds its licence to the hostname),
- labels `planetarium.managed=true`, `planetarium.instance=<name>` and `planetarium.foundry-version=<version>`,
  so Planetarium can find its containers again,
- its secrets file bind-mounted read-only as the image's `config.json`,
- the `foundry` network.

A spike on 2026-12-07 confirmed this works through the socket proxy. The feature itself is not built yet.

## Networks

| Network | Members | Internet |
|---|---|---|
| `backend` | planetarium, mysql | no |
| `admin` | planetarium, docker-proxy | no |
| `foundry` (fixed name) | planetarium, Foundry instances, cloudflared | yes |

The base stack owns the `foundry` network. Start it before the test stack, which joins the network
as `external`.

## Docker socket proxy

Planetarium talks to `tcp://docker-proxy:2375`, never to `/var/run/docker.sock`.
[tecnativa/docker-socket-proxy](https://github.com/Tecnativa/docker-socket-proxy) allows only the
API sections switched on in `compose.yaml` (containers, images, networks, volumes, info, events,
plus write requests). Everything else, such as secrets, swarm and plugins, returns 403.

This limits mistakes, not a determined attacker: with these permissions Planetarium can start any
image. Keep the web UI private (`127.0.0.1`, an SSH tunnel or Cloudflare Access).

## Data root

`PLANETARIUM_DATA_ROOT` (default `/srv/planetarium`) holds instance data, secrets and backups. It is
mounted at the **same path** inside the Planetarium container, because Planetarium passes these paths
to the Docker daemon when it creates Foundry containers, and the daemon resolves them on the host.

**Open question:** ownership. Planetarium runs as UID 1654, Foundry as UID 1000, and the folder is
created by root. To be settled when Planetarium starts writing there (e.g. a shared group, or
Planetarium setting ownership through a short-lived helper container).

## Verified (2026-12-07, Docker Desktop)

- Planetarium starts, migrates and shows **Connected** (MySQL, RawSql).
- Through the proxy: the Docker API answers and lists the running Foundry containers; `/secrets` returns 403.
- The `admin` network has no internet access.
- Planetarium reaches a test stack instance at `http://dev:30000` over the `foundry` network.
