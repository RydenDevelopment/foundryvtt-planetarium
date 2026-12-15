# FoundryVTT Planetarium

**One control room for all your Foundry VTT worlds.**

FoundryVTT Planetarium is a free, open-source, self-hosted web app for running several
[Foundry Virtual Tabletop](https://foundryvtt.com) servers side by side in Docker. It shows what
every server is doing, backs your worlds up safely and on schedule, and lets you clone a world or
a whole server in a few clicks, so you can spend your prep time on the game instead of the server.

A planetarium is a model of many worlds. This one keeps yours running.

> **Status: early development.** The features below are the goals for the first release (v1)
> and are being built now. See [PROGRESS.md](docs/PROGRESS.md) for what works today.

## Who it's for

- **Game masters who host Foundry themselves**, on a home server, a NAS or a small VPS.
- **GMs running more than one campaign**, each on its own Foundry server, or several campaigns
  taking turns on one licence.
- **Anyone who has lost a world** to a bad update, a full disk or a backup that wouldn't open,
  and wants that never to happen again.
- **Module developers** who want a separate dev server to test against copies of real worlds.

You don't need to be a Docker expert. If you can run a Docker Compose stack, Planetarium handles
the rest.

## Features (v1)

### See everything at a glance
- Every Foundry server (a **System** in Planetarium) in one list: online status, Foundry version,
  active world, all worlds and their game systems, and how much disk each one uses.
- Health monitoring: container status, CPU and memory, crash detection, and disk space warnings,
  including for your backup storage.
- A built-in Foundry log viewer, so you don't need to SSH in to see what went wrong.
- Start, stop and restart servers, or put one into maintenance right now.

### Never interrupt a session
- Planetarium checks whether players are connected before it does anything disruptive.
  If someone is in the game, scheduled jobs wait.
- One lock per server, so a backup and a clone never run on the same server at the same time.

### Backups you can trust
- Scheduled backups per server, with retention rules such as 7 daily, 4 weekly and 6 monthly.
- Consistent archives. Foundry's databases (LevelDB) can't be copied safely while a world is
  running, so Planetarium backs up closed worlds directly and briefly stops the server for the
  active one.
- Store backups locally and on any number of remote destinations through rclone
  (S3, Backblaze B2, Google Drive, another server and more) for a proper 3-2-1 setup.
- Backup history with size, duration and result.
- An automatic restore point before every change Planetarium makes to a server.

### Restore without fear
- Restore a whole server or a single world from any backup.
- **Restore to dev**: open a backup on your dev server first, to check it works before you need it.

### Clone in a few clicks
- Clone a world to another server, for example a live campaign to your dev server for testing,
  or a template world into a new campaign.
- Clone a whole server to set up a new campaign quickly.
- Planetarium warns you when the target server is missing the game system or modules the world needs.

### Dedicated or rotating worlds
- **Dedicated**: one world per server that starts automatically. The simple setup.
- **Rotating**: several worlds share one server and licence and take turns. Switch the active
  world in one click; Planetarium checks for players and restarts the server for you.

### New servers made easy
- A wizard creates a new Foundry server: name, subdomain, pinned Foundry version, mode and licence.
- **Licence vault**: your Foundry licence keys are stored encrypted and assigned to servers.
  Planetarium warns you if two player-facing servers share a key.
- Choose how Foundry is downloaded: store your Foundry account login (encrypted) for automatic
  downloads, or paste a timed download link each time and store no credentials at all.
- Every server gets its own admin key, typed in or copied from one in the vault.

### Stay informed
- An event log of what happened and when, with reports such as backups per system (count, size,
  newest backup, copies still pending or failed) and events per system by severity.
- Notifications on failures through Discord, ntfy or email.
- Export your Planetarium configuration.

### Built for self-hosters
- Runs as a single container next to your Foundry servers.
- Talks to Docker through a restricted socket proxy, never the raw Docker socket.
- Designed to sit behind a Cloudflare Tunnel and Cloudflare Access, with no open ports on your
  home network.

## Coming later

Planned ideas after v1 include module syncing through Git, a module and game system library
(**Atlas**), scheduled world rotation (**Orbit**), maintenance windows (**Eclipse**), and an
asset library on Cloudflare R2 that keeps every image link in your worlds up to date.

## Glossary

| In Planetarium | Means |
|---|---|
| System | A Foundry server (instance) |
| World | A Foundry world, the same as in Foundry |
| Atlas | The module library (planned) |
| Orbit | A schedule of worlds taking turns on one server (planned) |
| Eclipse | A maintenance window (planned) |

## Getting started

With Docker installed, download one file and start it:

```bash
curl -fsSLO https://raw.githubusercontent.com/RydenDevelopment/foundryvtt-planetarium/main/deploy/compose.yaml
docker compose up -d
```

Then open <http://localhost:31000>. See [INSTALLATION.md](INSTALLATION.md) for the full guide and custom settings.

## Built with

.NET 10, ASP.NET Core Blazor, Entity Framework Core and Docker.

## Contributing

The project is in early development. See [CONTRIBUTING.md](CONTRIBUTING.md) for how branches,
commits and pull requests work. Issues and ideas are welcome at
[RydenDevelopment/foundryvtt-planetarium](https://github.com/RydenDevelopment/foundryvtt-planetarium).

## License

FoundryVTT Planetarium is free and open source under the [MIT License](LICENSE).

## Disclaimer

FoundryVTT Planetarium is an unofficial community project. It is not affiliated with, endorsed by
or supported by Foundry Gaming LLC. Foundry Virtual Tabletop is made by Foundry Gaming LLC.
You need your own Foundry VTT licence for every server that players use at the same time.

### AI disclaimer

This project is developed with [Claude Code](https://claude.com/claude-code), Anthropic's
agentic coding tool, used for writing code and documentation and for researching the Foundry API.

The project is designed, directed and maintained by its author, a developer with 5+ years of
development experience. The author decides the architecture and scope, and reviews, tests and
verifies all AI-assisted code before it is merged. Every change goes through the same process:
a feature branch, automated tests, and a manual review of the result.
