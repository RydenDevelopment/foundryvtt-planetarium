# Changelog

All notable changes to FoundryVTT Planetarium. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.6.0] - 2026-12-15

The version handed in for the database course. No change to how Planetarium works.

### Changed
- The course documents and SQL scripts are gathered in `course-project/`, with a README as index.
  `PROGRESS.md` is now in `docs/`.
- The reflection is finished, and the known limitations are listed in the data model.

### Fixed
- Docs that no longer matched the app: the Vault can be edited, and creating servers is a preview.

## [0.5.1] - 2026-12-14

### Fixed
- Publishing the container image no longer hangs after the image is pushed: saving the build cache
  stops after 5 minutes and can't fail or hold up a release. No change to Planetarium itself.

## [0.5.0] - 2026-12-14

Planetarium manages Foundry servers: it finds, starts, stops and creates them, and keeps licences,
admin keys and the foundryvtt.com login encrypted in the Vault. Upgrading from 0.1.0 needs a one-time
database step: see Security below.

### Added
- A left menu with Overview, Systems, Backups, Vault, Event log and Settings. Pages that aren't built
  yet say what is coming.
- Dark theme by default (light if your system asks for it), a light theme, and a theme picker in
  Settings. The choice is saved in Planetarium, so every device shows the same theme.
- **Systems:** Planetarium finds the Foundry containers on its Docker host and shows each one's live
  status, running world, game system and players, refreshed every 15 seconds. Register a found
  container as a system, edit or archive it, and start, stop or restart it. Each system links to its
  hostname and its local address; the Foundry version is read from the server.
  Search, sort and page the list; expand a row to see the system's worlds.
- **Vault:** your licences with the systems that use them (a Shared badge when more than one does),
  and every key Planetarium keeps with what it is for. Values are never shown.
  Add, rename and delete licences (with their key); add, rename and delete keys. A value is set once:
  another value means a new key or licence. Save the foundryvtt.com login new servers download Foundry
  with; Planetarium logs in to foundryvtt.com to check it before saving.
- **New system** picks a licence and an admin key. An unused one from the Vault is suggested, else a new
  one. An unused admin key is linked as it is; sharing another system's licence, or copying any admin key
  into a new key for the system, has to be picked on purpose.
- **Backups:** the backup history, newest first, filtered by system, with each backup's world, size,
  who started it and how its copies stand; the backup schedules; and the destinations with what they store.
- **Event log:** the events, newest first, with severity, system, type and message, 25 per page.
- **Reports** under Event log: pick a report and press Generate. Backups per system (count, total and
  average size, newest backup, pending and failed copies) and Events per system (by severity, latest
  event, failed alerts). Backups are read through a new database view, `v_backup_overview`.
- **Course demo data:** Settings can load and remove example data for all tables (six systems, worlds,
  licences, three months of backups, jobs, events and alerts) from `docs/sql/seed.sql`, next to your real
  systems. Temporary, for the database course.
- **Players:** connected users and user accounts in the running world, e.g. 0/1 with only a GM account
  and nobody signed in.
- **World card:** opening a system shows each of its worlds with title, game system, description, next
  session, last played and picture (the world's, else its game system's, as Foundry does), with a
  running or paused pill; the running one first, with its users and who is online. The
  Worlds column counts them. Worlds are read from each world.json by a short-lived, read-only helper
  container (no network) and kept in the worlds table; a world that disappears is marked archived. The server's
  buttons (start, stop, edit, archive) sit in a drawer under the system, apart from the world.
- **Overview:** how many systems are registered, running and in session, and how many players are online.
- A warning when a licence is chosen that another system already uses.
- **Archived:** archiving a system stops its server and keeps it (name, hostname, licence, worlds)
  so it can be restored. The Archived list also shows Foundry servers Planetarium doesn't watch, with a
  "Not managed by Planetarium" pill on those it didn't create. Servers Planetarium created can be
  deleted permanently (container and data, after typing the name); others belong to their compose file.
- **New system:** Planetarium creates and starts a new Foundry server. Pick a version (published
  versions from Docker Hub, with a default), optionally a hostname or a timed download link. The
  server gets its own data volume and the first free port from 30000, open on your network.

### Fixed
- A changed theme now stays when you move to another page; before, it only showed on every page after a reload.
- The container image was missing Blazor's script (`_framework/blazor.web.js`), so pages in the image
  couldn't respond to clicks. 0.1.0 had the same problem, unnoticed because its page needed no clicks.

### Changed
- The web interface now defaults to port 31000 (was 8080), next to the Foundry servers' range from 30000.
- The database now holds Planetarium's full data model: instances, worlds, licences, secrets, settings,
  jobs, events, backups, backup destinations and schedules, and notification targets. An existing 0.1.0
  database is upgraded automatically at startup.
- The `Storage:QueryMode` value `RawSql` is now called `Sql`. The old value still works.
- The foundryvtt.com login, licence key and admin key come from the Vault. The `Foundry__CredentialsFile`
  setting (a felddy-format secrets file) is gone.

### Security
- Vault values are encrypted before they reach the database. The encryption keys are kept in
  Planetarium's data volume (`/app/data/keys`), so back that volume up together with the database.
- Planetarium runs as a MySQL user that can only read and write rows (`planetarium_app`); a second user
  (`planetarium_migrator`) updates the tables at startup. **Upgrading a 0.1.0 install needs a one-time
  step before you download the new `compose.yaml`**: see "Database users" in INSTALLATION.md.

## [0.1.0] - 2026-12-07

First preview. Planetarium installs and runs, but doesn't manage Foundry servers yet.

### Added
- One-file install: download `compose.yaml` and run `docker compose up -d`.
  It starts Planetarium, its database and a Docker access proxy, all with working defaults.
- Container image on `ghcr.io/rydendevelopment/foundryvtt-planetarium` for `linux/amd64` and `linux/arm64`.
- Web interface with a home page that shows whether Planetarium is connected to its database.
- Optional settings for port, version and time zone through a `.env` file.

[Unreleased]: https://github.com/RydenDevelopment/foundryvtt-planetarium/compare/v0.6.0...develop
[0.6.0]: https://github.com/RydenDevelopment/foundryvtt-planetarium/compare/v0.5.1...v0.6.0
[0.5.1]: https://github.com/RydenDevelopment/foundryvtt-planetarium/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/RydenDevelopment/foundryvtt-planetarium/compare/v0.1.0...v0.5.0
[0.1.0]: https://github.com/RydenDevelopment/foundryvtt-planetarium/releases/tag/v0.1.0
