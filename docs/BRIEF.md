# Project brief: Self-hosted FoundryVTT platform + FoundryVTT Planetarium

> Original brief, kept as the reference for scope and decisions. Decisions made after it was
> written (stack, course constraints, Git Flow, GitHub home) are in [PROGRESS.md](PROGRESS.md)
> and [CLAUDE.md](../CLAUDE.md).

## Context
- I run FoundryVTT on a home Linux server, exposed through a Cloudflare Tunnel.
- I'm a DM running several campaigns (e.g. Rime of the Frostmaiden, Curse of Strahd) on D&D 5.5 rules.
- I maintain several private Foundry modules, each containing compendium packs (e.g. classes/subclasses, maps & adventures, spells, items).
- Goal: move to a containerized multi-instance setup, and build a management tool, **FoundryVTT Planetarium**, that I'll eventually release to the Foundry community.
- I'll buy additional Foundry licenses once the setup works. License rule: one license per instance that is accessible to players at the same time; extra instances only I use (dev/prep) are fine on one license.

## Goals
1. **Containerize** the current setup into multiple Foundry instances, each with its own data volume.
2. **Planetarium MVP**: a free core tool to **monitor, clone and back up** instances.
3. **Module development**: write my own Foundry modules and test them against a dev instance. Claude helps with code and with researching the Foundry API.
4. Later: shared private modules via Git, module/system management, R2 asset library (see Later features).

## Name & terminology
- **External name: FoundryVTT Planetarium.** Used for the repo (`foundryvtt-planetarium`), container image, README, docs and release pages, so it's clear what the tool is for.
- **Internal name: Planetarium.** Used in the UI header, code namespaces (`Planetarium.Core`, `Planetarium.Web`, `Planetarium.Docker`), the compose service (`planetarium`) and config (`planetarium.yaml`).
- Before release: check Foundry's guidelines on using "FoundryVTT" in a product name, and add a line to the README that the project is unofficial and not affiliated with Foundry Gaming LLC.
- Metaphor: a planetarium is a model of many worlds, which is what the tool manages.

**Themed terms (top-level concepts only)**

| Concept | Term in UI/docs | Notes |
|---|---|---|
| Foundry instance | **System** | A star system holding one or more worlds |
| Foundry world | **World** | Same word as Foundry uses |
| Module library / module management | **Atlas** | Catalog of all modules and where they're used |
| World rotation schedule (rotating mode) | **Orbit** | Worlds take turns being active in a system |
| Maintenance window | **Eclipse** | A world/system goes dark for maintenance, then returns |

**Rule: don't overdo the theme.**
- Everything else uses **plain words**: Backups, Restore, Clone, Asset library, License vault, Settings, Notifications, Logs. Safety-critical features especially must be instantly understandable.
- The UI shows the plain meaning alongside themed terms where it helps, e.g. "System (Foundry instance)" in headings and tooltips, and the docs have a short glossary.
- **Code uses plain domain names** (`Instance`, `World`, `ModuleLibrary`, `RotationSchedule`, `MaintenanceWindow`), and the glossary maps them to the UI terms. This keeps the code readable for contributors.

## Product & release plan
- **The MVP is free and open source**: monitoring, cloning and backup/restore of instances. It should be useful on its own and a strong GitHub portfolio piece.
- Later features get built when the core is solid. Whether some of them become paid is **undecided**. I'll decide when I get there.
- Design for that option now: build later features as **separable modules** behind a feature flag/plugin boundary, so a paid tier or early access can be added without restructuring.
- Possible model (not decided): supporter/premium features via **Patreon** (Patreon collects and remits EU VAT on memberships). Licensing would use a small **Cloudflare Worker** license service: Patreon login, membership/tier check, then a **signed, expiring token** that the tool verifies offline with an embedded public key. Grace period when offline. An expired license locks features only, **never data, backups or restore**.
- Before release: add a clear license and disclaimer (see Name & terminology for the naming check).

## Target architecture (single Docker Compose stack)
- `felddy/foundryvtt` image, one service per instance (e.g. `frostmaiden`, `strahd`, `dev`), **pinned major version**, own named volume each, own license key via `.env`.
- `cloudflared` container on the same network, tunnel token in `.env`. **No published ports**: Cloudflare public hostnames point to `http://<service>:30000`. One subdomain per instance. Each instance sets `FOUNDRY_HOSTNAME`, `FOUNDRY_PROXY_SSL=true`, `FOUNDRY_PROXY_PORT=443`.
- `dev` instance bind-mounts module source from the repo into `Data/modules/<id>` for live development.
- `docker-socket-proxy` (tecnativa) on an isolated `admin` network so Planetarium gets limited Docker access, not the raw socket.
- `planetarium` mounts all instance volumes, the backup target and its own config volume. Its UI goes through the tunnel behind **Cloudflare Access**.
- Secrets in `.env`, never in Git; `.env` is included in (encrypted) backups.
- Watch out for: container UID/GID permissions between the Foundry containers and Planetarium on shared volumes.

## Key technical constraints
- Since v11, world data and compendium packs are **LevelDB**, which allows only one process to open a database at a time. **Never share a pack/world/Data folder between running instances.** A read-only mount doesn't help, because LevelDB writes lock/log files even when reading.
- Foundry holds world and module pack locks while a world is running, so **backups, clones and any writes to world data only run while the instance is stopped** (or at the setup screen). Copying LevelDB mid-write can produce a backup that won't open.

## Planetarium MVP (free core)
A containerized service with a web UI.

**Instances & monitoring**
- List of instances: status, Foundry version, active world, worlds and their game systems, data size.
- Start/stop/restart and "maintenance now".
- Player check: poll Foundry's status endpoint and **postpone scheduled jobs if players are connected**.
- Monitoring: container health, CPU/RAM, disk space alerts (including the backup target), crash detection, and a Foundry log viewer.

**Create instance & license handling**
- "New instance" wizard: name, subdomain, Foundry version (pinned), mode (dedicated/rotating), license, then generate the service definition and per-instance secrets, and start it.
- **License vault**: Foundry license keys stored **encrypted** in Planetarium and assigned to instances. Shows which key is on which instance and warns if two player-facing instances use the same key.
- Inject the license via the felddy image's options: `FOUNDRY_LICENSE_KEY` (the key itself, or an index into the account's licenses; prefer the explicit key, since index order can change). Without it, the image picks one of the account's licenses at random when using account login.
- Pass secrets through the image's **Docker secrets file** (presented to the container as `config.json`) rather than plain environment variables: license key, admin key, and account credentials if used.
- **Downloading Foundry itself is a user choice**, made in a **Settings view** (global default, overridable per instance):
  - **Account credentials**: Foundry username/password entered once in Settings, stored encrypted and passed to the image as secrets. The image then downloads new versions (and can fetch licenses) on its own, so creating and upgrading instances needs no extra steps.
  - **Manual download link**: no credentials stored. When creating or upgrading an instance, the wizard asks for a timed download link from the user's Foundry account (`FOUNDRY_RELEASE_URL`), with a short explanation of where to find it and that it expires. The license key then comes from the license vault.
  - Settings explains the trade-off: convenience vs not storing account credentials.
  - Use `CONTAINER_CACHE` in both cases so restarts don't re-download.
- Generate and store a random **admin key** (`FOUNDRY_ADMIN_KEY`) per instance, shown in Planetarium when needed.
- **EULA**: the image README says the license agreement is still shown on first visit. Planetarium does **not** auto-accept it: that's the user's acceptance. The wizard ends with a link to the new instance and a note to accept it once.
- Later: create the Cloudflare tunnel hostname and update R2 CORS as part of the wizard.

**Worlds within instances (dedicated vs rotating)**
- A Foundry instance runs **at most one world at a time**. Planetarium models **Instance → Worlds**, with worlds as first-class items (status, game system, size, last played, own backup/clone/restore actions).
- Two usage patterns, as a per-instance mode (same mechanics, different defaults and UI):
  - **Dedicated** (my case): one world per instance that **auto-launches** when the instance starts. The UI shows the instance and its world as one unit.
  - **Rotating**: several worlds on one instance (e.g. one license hosting several games on different nights). The UI shows the active world plus a **"switch to"** action per world.
- **Switching worlds**: run the player check, then set the instance's auto-launch world and restart it. This uses the officially supported "launch this world on startup" option (`world` in `options.json`; the felddy image exposes it as an environment variable) rather than undocumented setup-screen APIs. Verify the exact option name against the installed version.
- **Rotation schedule** (later, ties into the session schedule): e.g. "Tuesday 17:30: switch to Strahd world, Thursday 17:30: switch to Frostmaiden world".
- **Inactive worlds are closed**, so they can be **backed up, cloned, restored or edited** (e.g. module activation) **without stopping the instance**. Only the active world, and instance-wide data like installed modules, need the instance stopped or at the setup screen. Verify on the installed version that Foundry only holds locks on the active world's databases.
- Per-world settings that differ between the modes: backup schedule per world (rotating) vs per instance (dedicated).
- Licensing note: one rotating instance needs one Foundry license; several dedicated instances that are open to players at the same time need one license each.

**Backups & restore**
- Per-instance schedule (cron/presets) and retention (e.g. 7 daily / 4 weekly / 6 monthly).
- Destinations: a local path plus any number of rclone remotes (3-2-1).
- Consistent archives: inactive worlds are archived directly; the active world and instance-wide data need the instance stopped (after the player check), archived, then started.
- History (size, duration, status).
- **Restore**: a whole instance or a single world from any backup, and **"restore to dev instance"** to test backups.
- Automatic restore point before every Planetarium operation that writes to an instance.

**Clone**
- Clone a **world** to another instance (e.g. a live world to dev for testing, or a template world for a new campaign).
- Clone a **whole instance** (new service with a copy of the data volume), e.g. to set up a new campaign server.
- Clone runs from a consistent snapshot (source stopped, or from the latest backup).
- Warn about dependencies: the world's game system and active modules must be installed in the target instance.

**Core**
- Scheduler with **one lock per instance** (backup, clone and later sync never overlap).
- Notifications (Discord webhook / ntfy / email) on failures.
- SQLite for settings, job history and logs; config export.
- Checks at startup that external tools are present (e.g. rclone). They're bundled in the image.
- Later features plug in as separate modules (see Product & release plan).

**Cross-platform (Windows support later)**
- Instance control behind an interface: `IInstanceController` with `DockerController` (now) and `NativeProcessController` (later, for native Windows installs).
- Use path APIs, never hardcoded separators; configurable Foundry data path.
- Sanitize generated file names (Windows-forbidden characters, reserved names, path length).
- Docker endpoint configurable (Unix socket / named pipe / TCP via proxy).
- Run as a systemd service or Windows service from the same code if not containerized.
- CI builds and tests on both Linux and Windows.

## Later features (agreed ideas, built after the MVP)

### Module sync via Git (multi-writer, Git as the hub)
- Packs are stored in Git as **source files** (one JSON/YAML file per document, keyed by `_id`), using the official `@foundryvtt/foundryvtt-cli` to unpack/pack.
- Per run:
  1. Lock and stop the instances, then back them up.
  2. **Harvest** each instance: unpack its packs into a **clean** folder (so deletions show up), normalize volatile fields (e.g. `_stats.modifiedTime`), commit, `git pull --rebase`, push.
  3. Once **all** instances are harvested: **deploy**, which means compiling packs from the merged sources and rsyncing them into every instance's `Data/modules/<id>`.
  4. Start the instances and unlock.
- **Harvest must happen before deploy** for every instance, or its unsynced edits are lost.
- `_id`s must be preserved, because worlds reference compendium entries by UUID.
- On a real conflict (same document edited in two worlds between syncs), stop that module's sync and ask. Don't guess.
- **Conflict view** showing document names and field-level diffs (not raw IDs), where I pick the version that wins.
- Register a repo per module (branch, per-repo deploy key with write access to that repo only), and map modules to instances.
- Large binary assets go in Git LFS, or stay out of Git (e.g. in R2), configurable per module.
- `.gitattributes` with `* text=auto eol=lf` to avoid line-ending noise.
- Code-only module files could be shared, but the design is **one copy per instance, built from Git**.
- Fallback if this turns out too fiddly: a single authoring instance, with module compendiums locked in the live worlds.

### Atlas: module library (global view)
- Add a module by **manifest URL**: fetch `module.json`, show name/version/compatibility (Foundry version per instance, game system), download the zip from the manifest's `download` field and install into selected instances (default: all).
- Updates: compare installed vs manifest version, show "update available", update everywhere after a backup.
- Remove: **warn with the list of worlds where it's active**, deactivate in those worlds, then delete (copy kept in backup). Warn that content imported from the module may have broken links.
- Source per module: public manifest / private Git module / premium (account-bound, installed via Foundry, but still shown and toggleable).
- New modules need an instance restart to be recognized, so installs are queued for the maintenance window, or "install now" if nobody is connected.

### Game systems view
- Same kind of view for `system.json`: install/update/remove systems by manifest per instance, and show which worlds use which system.
- A world has exactly **one** system (set in `world.json`), so this is an overview rather than checkboxes.
- Removing a system that worlds use is blocked, with a list of those worlds.
- System updates can migrate world data irreversibly, so always back up first, ideally test on the dev instance.

### System → world → modules view
- Activation is **per world** (an instance can have several worlds): pick instance, then world.
- Module list sorted **active first, then inactive**, with checkbox, version and warnings (missing dependency, incompatible, not installed in this instance).
- Checking a module auto-checks its required dependencies (`relationships.requires`); unchecking one that others need gives a warning.
- Profiles (e.g. "5e baseline") to apply a set of modules at once.
- Also reads the current state from each world, as an overview of what's actually active.
- Mechanism (undocumented, verify per Foundry version): active modules are stored in the world setting `core.moduleConfiguration` (map of module ID → boolean) in the world's settings LevelDB (`worlds/<world>/data/settings`). Edit only while the world is closed, via the normal lock/backup pipeline. Planetarium checks the Foundry version and refuses to write if it doesn't recognize the storage format. (Foundry's own "Safe Configuration" changes modules from the setup screen, so editing outside a running world is a supported pattern.)
- Changes are saved as pending and applied in the maintenance window, or "apply now" (stop, back up, write, start).

### Asset library on Cloudflare R2
**Background**: I already store assets in a Cloudflare R2 bucket (S3-compatible), served through a **custom domain** that Foundry uses. I use a Foundry module of my own to handle R2's non-standard S3 behaviour for uploads inside worlds. Goal: one place to add/remove/organize all assets, and have every asset link in worlds (and module compendiums) rewritten to the R2 URL.

**Asset browser**
- Browse the bucket as folders; upload, rename/move, delete.
- Uses the **same R2 config** as my Foundry module (endpoint, bucket, custom domain as public base URL) so URLs stay consistent. Planetarium gets its own R2 API token, scoped to that bucket only.
- My module keeps handling uploads from inside Foundry; Planetarium complements it.

**Reference index (the core of this feature)**
- Scan all worlds and module pack sources and build an index: asset path/URL → every document and field that references it.
- Scan generically: walk **every string field** of every document (scenes, tiles, tokens, actors incl. prototype tokens, items, journal pages incl. `<img src>` in HTML, playlists/sounds, macros, notes, active effects, cards, user avatars, etc.) instead of a hardcoded field list, so it survives Foundry version changes.
- Enables: "where is this used?", **delete warning** if referenced, **find broken links** (referenced but missing), and **unused assets** (in the bucket but not referenced).

**Move/rename = rewrite**
- Moving or renaming an object in R2 (copy + delete) rewrites every reference in all worlds and module sources in the same operation.
- World rewrites follow the normal lock/backup pipeline (world closed, LevelDB). Module rewrites are made in the Git sources and deployed through module sync.

**Migration of local assets to R2**
- Per world: find references to local paths (e.g. `worlds/<id>/...`, `assets/...`, `modules/<id>/...`).
- Upload preserving folder structure, verify each object (HEAD + size/checksum), then rewrite links.
- **Dry run first** with a report of the documents and fields that would change.
- Keep local copies until verified; cleanup is a separate, explicit step.
- Bonus: once map/tile assets for private modules live in R2, those modules no longer need Git LFS.

**Things to get right**
- **CORS on the bucket** must allow every Foundry hostname, or images used as canvas textures fail (WebGL treats them as tainted). When an instance/subdomain is added, Planetarium should check this and ideally update the CORS policy itself.
- Public bucket means anyone with a URL can open an asset (e.g. unrevealed maps). Acceptable for a home game, but worth knowing.
- **Back up the bucket too** (rclone sync to local storage) so it's part of 3-2-1.

### Other later features
- **Foundry version upgrades**: per-instance version control. Upgrade the dev instance first, test a copy of a real world there, then promote. Major upgrades migrate worlds irreversibly, so take an automatic restore point before.
- **Session schedule**: start an instance before a session, stop it afterwards, and keep maintenance windows away from sessions. Optional Discord announcement.
- **Users across worlds**: Foundry users are per world. Overview of players per world, and creating the same player in several worlds at once.
- **Storage overview**: size per world and module, and detection of unused assets.
- **Audit log**: who/what changed which module, world or setting, and when.
- **Licensing** (if a paid tier is chosen): Patreon + Cloudflare Worker, as described in Product & release plan.

## Stack (proposed, not final)
- **.NET (ASP.NET Core + Blazor Server)**, hosted services, Quartz.NET for scheduling, Docker.DotNet, SQLite. Later: Foundry CLI (Node) via subprocess for module sync. Pros: built-in systemd/Windows service support, single-file publish, fits my other planned Blazor project, good portfolio piece.
- Alternative: Node/TypeScript throughout (same language as Foundry modules, direct CLI/LevelDB access).

## Roadmap
1. **Inventory the current setup**: Foundry version, data path, worlds, installed modules, private modules, current tunnel config. Take a full backup before changing anything.
2. Write `compose.yaml` and `.env.example`; migrate **one** instance and verify worlds, modules and assets. Keep the old install untouched until verified.
3. Add the `dev` instance with a bind-mounted module source.
4. Stopgap: a simple backup script plus a systemd timer until Planetarium handles backups.
5. **Planetarium MVP, step 1**: project skeleton, Docker control via the socket proxy, Instances view with monitoring and the player check, scheduler and locks.
6. **Planetarium MVP, step 2**: backups (local + rclone, retention, history) and restore (instance/world, restore to dev).
7. **Planetarium MVP, step 3**: clone (world and instance), notifications, config export. Release v1 as free and open source.
8. Later features, one at a time: module sync, module library and per-world activation (first verify how `core.moduleConfiguration` is stored in the installed Foundry version), game systems view, R2 asset library, and the rest. Decide on monetization then.
9. Add instances as licenses are bought.

## How I want to work with Claude
- Keep approvals on for destructive commands; show `sudo` commands for me to run myself.
- Snapshot configs before bigger changes.
- For Foundry API questions, check against the source shipped with the installed version (`resources/app/`) and the official API docs, not old blog posts.

**Restartable work (usage limits, context compaction, interruptions)**
- Claude can't see my plan usage; I check it myself with `/usage` or a status line usage meter.
- Work so that a session can end at any moment without losing anything:
  - **Small commits** after each finished step, on a feature branch.
  - Keep **`docs/PROGRESS.md`** in the repo up to date: done, in progress, the exact next step, and decisions made.
  - **Before risky operations** (migrations, anything touching real instance data): write the plan, current state and backup location to `docs/PROGRESS.md` first.
- When I say **"wrap up"**: finish or safely stop the current step, commit, update `docs/PROGRESS.md` with the next step, and stop.
- New sessions start with: read `CLAUDE.md`, this brief and `docs/PROGRESS.md`, then continue from the next step.
