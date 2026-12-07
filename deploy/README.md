# Base stack

The Docker Compose stack you install: Planetarium, its MySQL database and a Docker socket proxy.
Installation steps are in [INSTALLATION.md](../INSTALLATION.md#quick-setup); this file explains the design.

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
- its own named volume for `/data`,
- its Foundry credentials and licence as the image's `config.json` (the spike bind-mounted a file;
  without a host folder this becomes a small per-instance secrets volume or environment variables,
  decided when the feature is built),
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

## One file, no setup

Users download only `compose.yaml` and run `docker compose up -d`. So the file:

- has a default for every setting; `.env` is optional ([.env.example](.env.example)),
- lets MySQL generate its own root password; the database password defaults to `planetarium`, which
  is acceptable because MySQL is only on the internal `backend` network,
- needs no host folders.

`compose.build.yaml` adds the source build, for development and until the image is published.

## Storage

Planetarium keeps its own state in the `planetarium-data` volume. Foundry instances will each get
their own named Docker volume, created by Planetarium through the API. Backups and restores will run
in short-lived helper containers that mount the instance volume. This replaced an earlier plan for a
shared host folder, which needed a manual `mkdir` and clashed on file ownership (Planetarium is UID
1654, Foundry UID 1000).

## Verified (2026-12-07, Docker Desktop)

- With only `compose.yaml` in an empty folder and no `.env`, `docker compose up -d` starts the stack
  and Planetarium shows **Connected** on first start (image built locally, since it isn't published yet).
- Through the proxy: the Docker API answers and lists the running Foundry containers; `/secrets` returns 403.
- The `admin` network has no internet access.
- Planetarium reaches a test stack instance at `http://dev:30000` over the `foundry` network.
