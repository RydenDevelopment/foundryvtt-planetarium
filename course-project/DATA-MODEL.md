# Data model

Decisions about what Planetarium stores and how the tables are set up, made step by step.
Each decision records what was chosen; the reasoning behind it is in [REFLECTION.md](REFLECTION.md).

Steps: (1) what is stored, (2) entities for v1, (3) relationships, (4) columns and types,
(5) keys and constraints, (6) normalisation check, (7) SQL, (8) known limitations.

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

How (built 2026-12-14): Planetarium encrypts each value with ASP.NET Core Data Protection before the
INSERT, so `value_encrypted` holds only ciphertext and the database never sees a plain value. The
encryption keys are a key ring in Planetarium's data volume (`/app/data/keys`), not in the database: a
copy of the database alone can't be read. A key's `name` is the one the user types (for example
"Main admin password"). A licence's key is named after the licence (`licence/<label>`) and only shown
through its licence; the foundryvtt.com login has fixed names (`foundryvtt.com username`,
`foundryvtt.com password`).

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
| Instance → Jobs | one-to-many; a job may have no instance (nullable, see step 4) | `CASCADE`: the instance's job history is removed with it |
| Instance → Events | one-to-many; an event may have no instance (nullable) | `SET NULL`: the admin log is kept |
| Instance → Launch world | an instance launches at most one of its own worlds (nullable) | `RESTRICT` (changed in step 5): the app clears the launch world before deleting that world or the instance; then no launch world until one is picked |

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

**One admin key per instance, copied rather than shared** (user's choice, 2026-12-14). `instances.admin_key_secret`
keeps its unique key. When a new system should have "the same admin password" as another, Planetarium
copies the value into a new secret for the new system instead of pointing both at one row. No schema
change was needed, and changing one system's admin key later doesn't change the other's.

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
    backup_schedules ||--o{ backup_schedule_destinations : "copies to"
    backup_destinations ||--o{ backup_schedule_destinations : "used by"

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
        string name PK
    }
    settings {
        string name PK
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
    backup_schedule_destinations {
        int schedule_id FK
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

The diagram shows tables and their keys. The one view, `v_backup_overview`, is not an entity: it is a
saved query over `backups`, `instances`, `worlds`, `jobs` and `backup_copies` (see section 7).

## 4. Columns and types

> Keys and constraints (unique, check, foreign key actions) are step 5.

### General rules

| Kind of value | Type | Why |
|---|---|---|
| Ids | `int`, auto-increment | Far more rows than v1 will ever have; same type on MySQL and SQLite |
| Times | `datetime(6)`, always UTC, column name ends in `_utc` | `TIMESTAMP` stops in 2038 and converts time zones behind your back; UTC avoids daylight-saving gaps |
| Fixed lists (mode, status, kind) | `varchar(20)` with the value as text, e.g. `'Succeeded'` | Readable in a query result; MySQL `ENUM` doesn't exist in SQLite and is awkward to change. Allowed values are enforced with a `CHECK` in step 5 |
| Yes/no | `tinyint(1)` (`bool` in C#) | What MySQL uses for boolean |
| Sizes in bytes | `bigint` | Backups can exceed 2 GB (the `int` limit) |
| Text | `varchar(n)`, with n from a real limit where there is one | A length is a rule about the data, not just storage |
| Secret values | `text`, encrypted | Ciphertext length isn't known in advance |

### instances

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| name | varchar(200) | no | Display name, e.g. "Rime of the Frostmaiden" |
| service_name | varchar(63) | no | Container name; 63 is the DNS label limit |
| hostname | varchar(253) | yes | 253 is the DNS name limit |
| foundry_version | varchar(20) | no | Planetarium creates the container from it, so it is required (was nullable) |
| mode | varchar(20) | no | `Dedicated` or `Rotating` |
| licence_id | int | yes | → licences |
| admin_key_secret | varchar(100) | yes | → secrets |
| launch_world_id | int | yes | → worlds |
| created_utc | datetime(6) | no | |
| archived_utc | datetime(6) | yes | `NULL` = in use; set when the system is archived (added 2026-12-11, migration `InstanceArchive`) |

### worlds

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| instance_id | int | no | → instances |
| foundry_id | varchar(100) | no | Foundry's world id (folder name) |
| title | varchar(200) | no | Updated by each scan |
| archived_utc | datetime(6) | yes | `NULL` = active |

Removed compared with the skeleton: `is_active`, `game_system` and `last_played_utc` (read live, step 1).

### licences

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| label | varchar(100) | no | e.g. "Main licence" |
| key_secret | varchar(100) | no | → secrets |
| created_utc | datetime(6) | no | |

### secrets

| Column | Type | Null | Notes |
|---|---|---|---|
| name | varchar(100) | no | e.g. `licence/1/key`, `instance/frostmaiden/admin-key` (`key` is reserved in MySQL, see step 7) |
| value_encrypted | text | no | Encrypted by the app, never stored in plain text |
| updated_utc | datetime(6) | no | |

### settings

| Column | Type | Null | Notes |
|---|---|---|---|
| name | varchar(100) | no | e.g. `backups.default_destination` |
| value | varchar(2000) | no | Stored as text; the app converts it |
| updated_utc | datetime(6) | no | |

### jobs

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| instance_id | int | yes | → instances; `NULL` = a Planetarium-wide job, e.g. backing up its own settings |
| type | varchar(20) | no | `Backup`, `Restore`, `Clone`, `Start`, `Stop`, `Scan` |
| triggered_by | varchar(20) | no | `Schedule`, `User`, `System` (`trigger` is a reserved word in MySQL) |
| status | varchar(20) | no | `Queued`, `Running`, `Succeeded`, `Failed`, `Cancelled` |
| queued_utc | datetime(6) | no | |
| started_utc | datetime(6) | yes | |
| finished_utc | datetime(6) | yes | |
| error_message | varchar(2000) | yes | |

### events

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| occurred_utc | datetime(6) | no | |
| severity | varchar(20) | no | `Info`, `Warning`, `Error` |
| type | varchar(50) | no | e.g. `ContainerCrashed`, `WorldArchived`, `JobFailed` |
| message | varchar(1000) | no | |
| instance_id | int | yes | → instances |
| instance_name | varchar(200) | yes | Copy of the name at the time (step 3) |
| job_id | int | yes | → jobs |

### backup_schedules

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| instance_id | int | no | → instances |
| world_id | int | yes | → worlds; `NULL` = whole instance |
| cron | varchar(100) | no | e.g. `0 4 * * *` |
| keep_daily | smallint | no | Retention |
| keep_weekly | smallint | no | |
| keep_monthly | smallint | no | |
| is_enabled | tinyint(1) | no | |
| last_run_utc | datetime(6) | yes | Finds runs missed while Planetarium was down |

Destinations are chosen per schedule (one, several or all) through the junction table below.

### backup_schedule_destinations (junction)

| Column | Type | Null | Notes |
|---|---|---|---|
| schedule_id | int | no | → backup_schedules |
| destination_id | int | no | → backup_destinations |

### backup_destinations

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| name | varchar(100) | no | |
| kind | varchar(20) | no | `Local` or `Rclone` |
| location | varchar(500) | no | A path, or `remote:path` for rclone |
| credentials_secret | varchar(100) | yes | → secrets |
| is_enabled | tinyint(1) | no | |

### backups

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| instance_id | int | yes | → instances (`NULL` after the instance is deleted) |
| world_id | int | yes | → worlds; `NULL` = whole instance, or world deleted |
| job_id | int | yes | → jobs |
| instance_name | varchar(200) | no | Copy at the time (step 3) |
| world_title | varchar(200) | yes | Copy at the time; `NULL` = whole-instance backup |
| foundry_version | varchar(20) | no | Version it was taken from; needed to restore safely |
| notes | varchar(500) | yes | Free text from the user |
| file_name | varchar(255) | no | |
| size_bytes | bigint | no | |
| sha256 | char(64) | no | Checksum, to verify copies |
| created_utc | datetime(6) | no | |

### backup_copies (junction)

| Column | Type | Null | Notes |
|---|---|---|---|
| backup_id | int | no | → backups |
| destination_id | int | no | → backup_destinations |
| path | varchar(1000) | no | Where the copy is on that destination |
| status | varchar(20) | no | `Pending`, `Copied`, `Verified`, `Failed` |
| copied_utc | datetime(6) | yes | |
| verified_utc | datetime(6) | yes | |

### notification_targets

| Column | Type | Null | Notes |
|---|---|---|---|
| id | int | no | |
| name | varchar(100) | no | |
| kind | varchar(20) | no | `Discord`, `Ntfy`, `Email` |
| target_secret | varchar(100) | no | → secrets (webhook URL, topic or address) |
| min_severity | varchar(20) | no | Only events at or above this are sent |
| is_enabled | tinyint(1) | no | |

### event_deliveries (junction)

| Column | Type | Null | Notes |
|---|---|---|---|
| event_id | int | no | → events |
| target_id | int | no | → notification_targets |
| status | varchar(20) | no | `Pending`, `Sent`, `Failed` |
| attempts | smallint | no | |
| sent_utc | datetime(6) | yes | |
| error_message | varchar(1000) | yes | |

### Decided in this step
- **No player-facing flag.** When a licence that another instance already uses is picked, the UI shows a
  warning naming that instance. Nothing is blocked: sharing is the owner's risk.
- **Jobs may have no instance** (`jobs.instance_id` nullable), for Planetarium-wide jobs. This corrects
  step 3's table; the diagram already showed it.
- **Destinations per schedule:** many-to-many between schedules and destinations
  (`backup_schedule_destinations`), so a schedule can use one, several or all destinations.
  "All" in the UI ticks every current destination; a destination added later is not picked up
  automatically. What is stored is exactly what the schedule uses.
- **Backups have free-text notes, no reason column.** Retention treats every backup the same.

## 5. Keys and constraints

### Primary keys
- Every entity table has a surrogate key `id int AUTO_INCREMENT`. Names and Foundry ids can change
  (a world's title, an instance's name); an id never does, so foreign keys never need updating.
- `secrets` and `settings` use their text `name` as the primary key: the name is how the app looks a value
  up, it never changes, and nothing else identifies the row.
- Junction tables have a **composite primary key** of their two foreign keys, e.g.
  `PRIMARY KEY (backup_id, destination_id)`: one row per pair by definition, and a retry updates that row.

### Unique keys

| Table | Columns | Why |
|---|---|---|
| instances | service_name | Container names must be unique in Docker |
| worlds | instance_id, foundry_id | A scan matches worlds on these (step 2) |
| worlds | instance_id, id | Needed as the target of the composite foreign keys below |
| licences | key_secret | One secret per licence |
| instances | admin_key_secret | One secret per instance |
| backups | file_name | Two backups never share a file |
| licences, backup_destinations, notification_targets | label / name | Picked from lists in the UI; duplicate names would be confusing |

A unique key on a nullable column (`admin_key_secret`) allows any number of `NULL`s on both MySQL and SQLite.

### Foreign keys
The actions decided in step 3:

| Foreign key | On delete |
|---|---|
| worlds.instance_id → instances | `CASCADE` |
| jobs.instance_id → instances | `CASCADE` |
| events.instance_id → instances | `SET NULL` |
| events.job_id → jobs | `SET NULL` |
| backups.instance_id → instances | `SET NULL` |
| backups.world_id → worlds | `SET NULL` |
| backups.job_id → jobs | `SET NULL` |
| backup_copies.backup_id → backups | `CASCADE` |
| backup_copies.destination_id → backup_destinations | `RESTRICT` |
| backup_schedules.instance_id → instances | `CASCADE` |
| backup_schedules (instance_id, world_id) → worlds (instance_id, id) | `CASCADE`; composite, so a schedule's world always belongs to its instance. A `NULL` world_id (whole-instance schedule) skips the check |
| backup_schedule_destinations.schedule_id → backup_schedules | `CASCADE` |
| backup_schedule_destinations.destination_id → backup_destinations | `RESTRICT`, like copies: a destination in use can't be deleted |
| event_deliveries.event_id → events | `CASCADE` |
| event_deliveries.target_id → notification_targets | `CASCADE` |
| instances.licence_id → licences | `RESTRICT` |
| licences.key_secret, instances.admin_key_secret, backup_destinations.credentials_secret, notification_targets.target_secret → secrets | `RESTRICT` |
| instances (id, launch_world_id) → worlds (instance_id, id) | `RESTRICT`; composite, so the launch world always belongs to the instance (see below) |

`backups.world_id` stays a plain foreign key: a composite one would set `instance_id` to `NULL` too
when only the world is deleted.

**Tested on MySQL 8.4 and SQLite (2026-12-10)** for the launch world:
- Plain foreign key with `SET NULL`: deleting an instance that has a launch world works on both (the
  loop instances → worlds → instances is no problem). But nothing stops an instance from pointing at
  another instance's world.
- Composite foreign key `(id, launch_world_id) → worlds (instance_id, id)`: both databases reject
  another instance's world. It can't use `SET NULL` (MySQL error 1830: `id` can't become `NULL`), so it is
  `RESTRICT`: on MySQL the launch world must be cleared before that world or its instance is deleted.
  SQLite allows the instance delete without clearing it first.

### Check constraints
MySQL enforces `CHECK` since 8.0.16; SQLite always has. MySQL doesn't allow a `CHECK` on a column that a
foreign key action changes, so none of these touch foreign key columns.

| Table | Check |
|---|---|
| instances | `mode IN ('Dedicated', 'Rotating')` |
| jobs | `type IN ('Backup', 'Restore', 'Clone', 'Start', 'Stop', 'Scan')` |
| jobs | `triggered_by IN ('Schedule', 'User', 'System')` |
| jobs | `status IN ('Queued', 'Running', 'Succeeded', 'Failed', 'Cancelled')` |
| jobs | `finished_utc IS NULL OR started_utc IS NOT NULL AND finished_utc >= started_utc` |
| events | `severity IN ('Info', 'Warning', 'Error')` |
| backup_schedules | `keep_daily >= 0 AND keep_weekly >= 0 AND keep_monthly >= 0` |
| backup_destinations | `kind IN ('Local', 'Rclone')` |
| backups | `size_bytes >= 0` |
| backup_copies | `status IN ('Pending', 'Copied', 'Verified', 'Failed')` |
| backup_copies | `status NOT IN ('Copied', 'Verified') OR copied_utc IS NOT NULL` (added in step 6) |
| backup_copies | `status <> 'Verified' OR verified_utc IS NOT NULL` (added in step 6) |
| notification_targets | `kind IN ('Discord', 'Ntfy', 'Email')`, `min_severity IN ('Info', 'Warning', 'Error')` |
| event_deliveries | `status IN ('Pending', 'Sent', 'Failed')`, `attempts >= 0` |

`events.type` has no check: new event types are added often and are only ever written by the app.

### Indexes
MySQL indexes every foreign key column automatically; the migrations add the same indexes for SQLite.
Extra indexes for the queries in step 7: `backups (created_utc)` and `events (occurred_utc)`, since
both are listed newest first and paged.

### Decided in this step
- **Launch world: composite foreign key with `RESTRICT`.** The database guarantees an instance only
  launches one of its own worlds. Deleting that world or the instance clears `launch_world_id` first, in
  the same transaction. This replaces step 3's `SET NULL`.
- **Per-world schedules: composite foreign key with `CASCADE`**, for the same guarantee.
- **Junction tables: composite primary keys.**
- **Unique names** for licences, backup destinations and notification targets.

## 6. Normalisation check

Target: **third normal form (3NF)** for every table, with the few deliberate exceptions listed below.

### First normal form: one value per field, no repeating groups
- Every column holds one value. Lists are rows in a table, not text in a column: a schedule's
  destinations are rows in `backup_schedule_destinations`, not `"1,3,4"` in a column.
- `backup_schedules.cron` and `backup_destinations.location` are each one value to the database (a cron
  expression, a path or rclone `remote:path`); the database never needs a part of them on its own.
- `secrets.name` (e.g. `licence/1/key`) follows a naming pattern, but nothing reads meaning out of it:
  tables refer to a secret through a foreign key, so the pattern is only for people.

### Second normal form: no column depends on only part of a composite key
Only the junction tables have composite keys, and each of their columns depends on the whole pair:
- `backup_copies`: the path, status and times describe one backup **on one destination**.
- `event_deliveries`: the status, attempts and times describe one event **sent to one target**.
- `backup_schedule_destinations`: no columns besides the key.

### Third normal form: no column depends on another non-key column
Checked table by table. Values that can be calculated are not stored: the number of backups, the latest
backup, total size, whether a licence is shared. Those come from queries and views (step 7).

Deliberate exceptions:

| Column(s) | Looks like a copy of | Why it is kept |
|---|---|---|
| `backups.instance_name`, `backups.world_title`, `events.instance_name` | `instances.name`, `worlds.title` | A **historical fact**: the name *when the backup or event happened*. It must survive deleting or renaming the instance (step 3). Never updated afterwards |
| `backups.foundry_version` | `instances.foundry_version` | The version the backup was *taken from*, also historical; a restore checks it |
| `backups.instance_id` next to `backups.world_id` | `worlds.instance_id` | A deleted world's backups (`world_id` set to `NULL`) still need their instance, and per-instance reports stay a plain `GROUP BY instance_id`. A composite foreign key can't guard it (deleting the world would clear both columns), so the app sets both from the same world |
| `backup_copies.status` next to `copied_utc` / `verified_utc` | partly the times | `Pending` and `Failed` can't be read from the times, so status stays. `CHECK` constraints (step 5) stop the two from disagreeing |

### Key/value tables
`settings` and `secrets` are key/value tables: one row per setting instead of one column per setting. The
cost is that the database can't check a setting's type (every value is text). It is accepted because
settings are added and removed with app versions without a schema change, and only the app writes them.

### Decided in this step
- **3NF everywhere**, except the four documented exceptions above.
- **Backups keep both `instance_id` and `world_id`**; the app keeps them consistent.
- **Copy status stays, guarded by `CHECK`s** that tie it to its timestamps.

## 7. SQL

### Schema (done 2026-12-10)
The model is built with EF Core and created by the `DataModelV1` migration for each provider; the result
is in [course-project/sql/mysql-schema.sql](sql/mysql-schema.sql) and [course-project/sql/sqlite-schema.sql](sql/sqlite-schema.sql).
Verified on MySQL 8.4 and SQLite: every repository test passes in both query modes on both databases,
and a 0.1.0 database with data upgrades cleanly.

Changes and findings while building it:
- **`key` became `name`** in `secrets` and `settings`: `key` is a reserved word in MySQL, and the SQL rules
  forbid backticks.
- **Deleting an instance** is now: clear `launch_world_id`, then delete the instance. Worlds, jobs and
  schedules go by `ON DELETE CASCADE`; the old explicit "delete the worlds first" statement is gone.
  Deleting a world first clears it as a launch world.
- **The migrations are hand-edited in three places** (each marked with a comment in the migration):
  - EF wanted to remove `AUTO_INCREMENT` from `instances.id`, because `id` is also part of the composite
    launch-world foreign key. That change is removed, so `id` keeps it.
  - EF guessed that `last_played_utc` was renamed to `archived_utc`. That would have marked every played
    world as archived, so it is a drop and an add instead.
  - `foundry_version` becomes `NOT NULL`: existing `NULL`s are set to `''` first, and no default is left.
- **SQLite only:** rebuilding `instances` for the composite foreign key needs a unique index on
  `worlds (instance_id, id)` before the old table is replaced, so the migration creates one first. After
  the rebuild, SQLite's `instances.id` is a plain `INTEGER PRIMARY KEY` without `AUTOINCREMENT`: ids are
  still generated, but SQLite may reuse the highest id after it is deleted.

### Archived systems (2026-12-11)
`instances.archived_utc` (migration `InstanceArchive`): a system that is no longer in use is marked, not
deleted, so its backups, jobs and events keep pointing at it and it can be restored. The Systems search
shows either the systems in use or the archived ones, depending on whether `archived_utc` is set.

### View `v_backup_overview` (2026-12-11)
One row per backup, with:

| Column | From | Notes |
|---|---|---|
| backup_id, created_utc, instance_id, world_id, foundry_version, notes, file_name, size_bytes | backups | |
| instance_name | `COALESCE(instances.name, backups.instance_name)` | The current name; the saved name if the system was deleted |
| world_title | `COALESCE(worlds.title, backups.world_title)` | The same for the world |
| job_status, triggered_by | jobs | `NULL` when the job is gone |
| copies, verified_copies, copied_copies, pending_copies, failed_copies | backup_copies | `COUNT(CASE WHEN status = ... THEN 1 END)` |

- **Why a view:** the backup list and the "backups per system" report need the same five-table join;
  the view writes it once, and the queries on top stay short.
- **LEFT JOINs** keep backups whose system, world, job or copies are gone (the foreign keys are
  `SET NULL`, see section 5).
- **Read-only:** the view groups rows, so it can't be updated; all changes go to the tables.
- **Created by hand:** EF Core never creates views, so the `CREATE VIEW` is written in the
  `BackupOverviewView` migration (the same SQL for MySQL and SQLite). EF maps it as a keyless entity
  for the Linq query mode.

### Course queries (done 2026-12-11)
- Test data: `course-project/sql/seed.sql` (removal: `seed-remove.sql`).
- Search with `LIKE`, sorting and paging, with JOINs: `InstanceQueries.Search`.
- `GROUP BY` reports: `BackupOverviewQueries.BackupsPerSystem` (on the view) and
  `EventQueries.EventsPerSystem` (with a derived table).
- Event list with `LIMIT`/`OFFSET`: `EventQueries.Latest`.

### Security (2026-12-12)
Two MySQL users, chosen by the user: `planetarium_app` (`SELECT, INSERT, UPDATE, DELETE`) for the app
and `planetarium_migrator` (owns the database) for the migrations; no separate report user. Script:
[course-project/sql/security.sql](sql/security.sql). The write-up (SQL injection, least privilege, the `ON DELETE`
rules above) is in [REFLECTION.md](REFLECTION.md#security).

## 8. Known limitations

| Limitation | Why, and what it means |
|---|---|
| MySQL and the SQL query mode are temporary | They are there for the course. Afterwards the `Sql` mode is removed and the app moves to SQLite, so both modes are kept equal by the same tests until then |
| Nine tables are filled only by the test data | The app writes `instances`, `worlds`, `licences`, `secrets` and `settings`. `jobs`, `events`, `event_deliveries`, `backups`, `backup_copies`, `backup_destinations`, `backup_schedules`, `backup_schedule_destinations` and `notification_targets` have their schema, constraints and queries, but taking backups and sending alerts come in later versions. Until then the Backups pages and the Event log show the demo data |
| Demo secrets can't be read | `seed.sql` stores `DEMO-NOT-A-REAL-SECRET` instead of ciphertext, because encrypted values only work with the key ring they were made with. The demo licences and keys list fine, but their values can't be read or used |
| Secrets depend on the key ring | The encryption keys are in Planetarium's data volume, not in the database. A database restored without the same key ring can't read its secrets, which then have to be set again. The two must be backed up together |
| `secrets` and `settings` are key/value tables | A deliberate choice (step 6): each row is one value, so the database can't check the type or meaning of a value; the C# code does |
| Renaming a key copies its row | A key's name is the primary key other tables point at. Rather than adding `ON UPDATE CASCADE` to four foreign keys, a rename inserts a copy under the new name, moves the references and deletes the old row, all in one transaction |
| No admin user name for Foundry 14 | Foundry 14 can require a user name as well as the admin key, but the `felddy/foundryvtt` image rewrites Foundry's options on every start and has no setting for it. Servers use the admin key only |
