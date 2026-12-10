# Changelog

All notable changes to FoundryVTT Planetarium. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed
- The database now holds Planetarium's full data model: instances, worlds, licences, secrets, settings,
  jobs, events, backups, backup destinations and schedules, and notification targets. An existing 0.1.0
  database is upgraded automatically at startup.
- The `Storage:QueryMode` value `RawSql` is now called `Sql`. The old value still works.

## [0.1.0] - 2026-12-07

First preview. Planetarium installs and runs, but doesn't manage Foundry servers yet.

### Added
- One-file install: download `compose.yaml` and run `docker compose up -d`.
  It starts Planetarium, its database and a Docker access proxy, all with working defaults.
- Container image on `ghcr.io/rydendevelopment/foundryvtt-planetarium` for `linux/amd64` and `linux/arm64`.
- Web interface with a home page that shows whether Planetarium is connected to its database.
- Optional settings for port, version and time zone through a `.env` file.

[Unreleased]: https://github.com/RydenDevelopment/foundryvtt-planetarium/compare/v0.1.0...develop
[0.1.0]: https://github.com/RydenDevelopment/foundryvtt-planetarium/releases/tag/v0.1.0
