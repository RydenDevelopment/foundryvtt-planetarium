# Data model

Decisions about what Planetarium stores and how the tables are set up, made step by step.
Each decision records what was chosen; the reasoning behind it is in [REFLECTION.md](../REFLECTION.md).

Steps: (1) what is stored, (2) entities for v1, (3) relationships, (4) columns and types,
(5) keys and constraints, (6) normalisation check, (7) SQL.

## 1. What is stored

**Rule:** the database holds persistent data that Planetarium owns. Anything a Foundry instance or
Docker owns is read live from them when needed, never copied into the database.

| Stored (owned by Planetarium) | Read live (owned by Foundry or Docker) |
|---|---|
| Configuration the user sets: instance name, Foundry version to run, hostname, licence, world to launch | Container status and health |
| What Planetarium did: backups, jobs, events | Which world is running, connected players |
| Settings and encrypted secrets | Installed Foundry version, world titles, systems, sizes |

An instance's configuration is owned by Planetarium: Planetarium creates the container from it and can
recreate it. The container itself is owned by Docker.

Follows from this: `worlds.is_active` (the running world) is removed.

## 2. Entities

### Worlds

A small `worlds` table is kept as a **reference table**. It links Planetarium's own data (for example a
backup schedule) to a specific world on a specific instance, so other tables can point at it with a
foreign key.

- **Contents:** a bare-bones row per world that exists on an instance: the instance it belongs to,
  Foundry's world id and the world's name. These rarely change, so the row rarely needs updating.
  Everything else (game system, size, last played) is read live from Foundry.
- **Kept up to date by scanning:** every scan of an instance adds rows for new worlds and updates names.
- A row means the world **exists** on the instance, not that it is running; which world is running is read live.
- **Matching:** worlds are matched on instance + Foundry's world id, never on name. The id is the world's
  folder name and can't be changed in Foundry (the field is disabled in Edit World); the title can.
  Same id with a new title is a rename: the name is updated. A new id is a new world: a row is added.
- **Archived worlds:** when a scan no longer finds a world, its row is not deleted but **archived**, so
  data that refers to it (such as backups) is kept. The UI lists archived worlds in a collapsed section,
  where a world can later be restored from a backup or deleted permanently.
  - Stored as one **nullable timestamp** on the world: `NULL` means active, a date means archived and when.
    One column holds one fact, so it can't contradict itself.
  - Restoring sets it back to `NULL`. The history of every archive and restore, with times, is kept in
    the events log (designed in step 2).
  - If a scan finds an archived world's id again, the same row is restored, keeping its history.

This refines the rule in step 1: stable identifying data from Foundry (ids and names) may be stored so
Planetarium's own data can refer to it; data that changes often is always read live.

### Jobs and events

Two separate entities:
- A **job** is an operation Planetarium runs (backup, restore, clone, start, stop, scan). It has a start,
  an end and a result.
- An **event** is something that happened at one moment: a crash reported by Docker, a disk alert, a world
  archived or restored, a setting changed, a job that failed. Events form the admin log.

Planetarium triggers both itself; no OS scheduler or external script is needed:
- Scheduled jobs run from a scheduler inside Planetarium. Each schedule stores when it last ran, so runs
  missed while Planetarium was down are found at startup.
- Manual jobs are started from the UI and run by the same job runner (one lock per instance).
- Events come from Docker's event stream (through the socket proxy) and from Planetarium's own actions.

### Secrets

One table holds every encrypted value as a **key/value store**: licence keys, admin keys, Foundry account
credentials, the Cloudflare tunnel token and similar. Values are encrypted; nothing secret is stored in
plain text anywhere else.

### Settings

Settings are a **key/value store** (one row per setting), not one wide row with a column per setting.
Planetarium has a single user, so a fixed one-row table would add nothing.

### Licences

A **licence** is its own entity with the metadata Planetarium needs (such as a label and which instance
uses it). The licence key itself lives in the secrets table.

### Backups

Three entities:
- **Backup schedule:** when backups run and how many are kept, per instance or per world.
- **Backup destination:** where backups are stored: a local path and any number of rclone remotes.
- **Backup:** a backup that was made. It is separate from the job that created it: the job is the record
  of the operation, the backup is a file that can be restored, kept or removed.

### Notifications

The **event log is the message**: a notification is an event (for example "backup failed") sent to one
or more **notification targets** (a Discord webhook, an ntfy topic, an email address). Targets are their
own entity; secret parts such as webhook URLs live in the secrets table.

One event can go to many targets, and one target receives many events: a many-to-many relationship.
How it is stored (a junction table with delivery time and status) is decided in step 3.

## 3. Relationships

### Instance → Licence

Many-to-one: an instance uses at most one licence, and one licence can be assigned to several instances.
Sharing a licence between player-facing instances shows a warning, but is allowed: the owner decides.
Licences are owned permanently by the user, so a licence stays even when instances are removed.

### Deleting

Rows are **deleted for real** (no soft-delete flag).

**Important entities are only ever deleted directly**, never as a side effect of deleting something else:
licences and secrets (licence keys, admin keys, credentials, tokens). Foreign keys that point at them use
`ON DELETE RESTRICT`, so a licence or secret that is still in use can't be deleted until nothing refers
to it. Deleting an instance never deletes its licence or secrets.

### Instance → its children

| Relationship | Cardinality | On delete of the parent |
|---|---|---|
| Instance → Worlds | one-to-many; a world always belongs to one instance | `CASCADE`: the world rows are removed with the instance |
| Instance → Jobs | one-to-many | `CASCADE`: the instance's job history is removed with it |
| Instance → Events | one-to-many; an event may have no instance (nullable) | `SET NULL`: the admin log is kept |
| Instance → Launch world | an instance launches at most one of its own worlds (nullable) | `SET NULL` when that world is deleted: no launch world until one is picked |

### Backups

| Relationship | Cardinality | On delete of the parent |
|---|---|---|
| Backup → Instance / World | a backup is of a whole instance or of one world (nullable) | `SET NULL`: backups outlive the instance or world they came from, so they can still be restored |
| Backup → Job | the job that made it (nullable) | `SET NULL`: the backup survives its job |
| Backup ↔ Destination | many-to-many through a **junction table**, one row per copy (path, status) | Deleting a backup `CASCADE`s its copy rows. A destination that still holds copies can't be deleted (`RESTRICT`). |

### Backup schedules

| Relationship | Cardinality | On delete of the parent |
|---|---|---|
| Backup schedule → Instance | always one instance (required) | `CASCADE` |
| Backup schedule → World | optional, for per-world schedules on rotating instances | `CASCADE` |

### Events and notifications

| Relationship | Cardinality | On delete of the parent |
|---|---|---|
| Event → Job | optional | `SET NULL`: log entries survive their job |
| Event ↔ Notification target | many-to-many through a **junction table**, one row per delivery (time, status) | Deleting an event or a target `CASCADE`s its delivery rows |

### Secrets

Licences, instances (admin key), backup destinations and notification targets point at the secrets they
use. All of these foreign keys are `RESTRICT` (see Deleting).

### To carry into step 4

- Events and backups lose their instance link when an instance is deleted, so they store the instance
  (and world) name as text when they are created.

### ER diagram

Only keys and links are shown; columns and types are decided in step 4, and the keys of the junction
tables in step 5. Table names are working names.

```mermaid
erDiagram
    licences |o--o{ instances : "assigned to"
    instances ||--o{ worlds : "has"
    worlds |o--o| instances : "launch world"
    instances |o--o{ jobs : "runs"
    instances |o--o{ events : "about"
    jobs |o--o{ events : "reported by"

    instances ||--o{ backup_schedules : "scheduled for"
    worlds |o--o{ backup_schedules : "per-world schedule"
    instances |o--o{ backups : "backup of"
    worlds |o--o{ backups : "backup of"
    jobs |o--o| backups : "made by"
    backups ||--o{ backup_copies : "copied as"
    backup_destinations ||--o{ backup_copies : "stores"

    events ||--o{ event_deliveries : "sent as"
    notification_targets ||--o{ event_deliveries : "receives"

    secrets ||--o| licences : "licence key"
    secrets ||--o| instances : "admin key"
    secrets |o--o| backup_destinations : "credentials"
    secrets |o--o| notification_targets : "webhook / address"

    instances {
        int id PK
        int licence_id FK
        string admin_key_secret FK
        int launch_world_id FK
    }
    worlds {
        int id PK
        int instance_id FK
    }
    licences {
        int id PK
        string key_secret FK
    }
    secrets {
        string key PK
    }
    settings {
        string key PK
    }
    jobs {
        int id PK
        int instance_id FK
    }
    events {
        int id PK
        int instance_id FK
        int job_id FK
    }
    backup_schedules {
        int id PK
        int instance_id FK
        int world_id FK
    }
    backups {
        int id PK
        int instance_id FK
        int world_id FK
        int job_id FK
    }
    backup_destinations {
        int id PK
        string credentials_secret FK
    }
    backup_copies {
        int backup_id FK
        int destination_id FK
    }
    notification_targets {
        int id PK
        string target_secret FK
    }
    event_deliveries {
        int event_id FK
        int target_id FK
    }
```
