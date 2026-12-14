# Reflection

My own notes on the reasoning behind this project: why I chose what I chose, what I learned,
and what I would do differently. Written by me, not generated.

## Why this project

## Architecture choices
<!-- e.g. Blazor Server, Docker Compose, repository pattern, one context per operation -->

## Raw SQL vs LINQ
<!-- What the course asked for, how the two modes compare, what I noticed writing both -->

## MySQL vs SQLite
<!-- Why MySQL now, why SQLite later, what differed between them -->

## Security (course criterion 13)
<!-- Draft written by Claude on request (2026-12-12): rewrite it in my own words before handing in. -->

Three layers, each one stopping what gets past the one before.

### 1. SQL injection: user text is never SQL

Every query lives in `src/Planetarium.Data/Repositories/Sql/Queries/` with `@Name` placeholders, and
the C# code passes the values separately, as parameters (`SqlInstanceRepository.SearchAsync`). The driver handles a value as
a value: quoted and escaped, never read as SQL. Typing `'; DROP TABLE instances; --` in the
Systems search box searches for that text, finds nothing and drops nothing.

Two places needed more than a parameter:
- **Sorting.** A column name can't be a parameter, and gluing the clicked column into `ORDER BY`
  is the classic hole. Instead `@Sort` is a plain value and a `CASE` per column picks what to sort on
  (`InstanceQueries.Search`). In C# the sort is an enum, so only known columns can be asked for.
- **LIKE.** `%` and `_` are wildcards even inside a parameter. The pattern is built in C# with `!` as
  escape character (`LIKE @Pattern ESCAPE '!'`), so `100%` finds "100%" and not everything.
- Paging uses `LIMIT @Take OFFSET @Skip`, and the page size is capped in C# (`Paging.MaxPageSize`).

Tests (`RepositoryTestBase`, both query modes, SQLite and MySQL): searching for
`'; DROP TABLE instances; --`, `' OR '1'='1` and `%' OR 1=1 --` finds nothing and the table is
still there; a system named `Robert'); DROP TABLE instances; --` is saved and read back unchanged.

### 2. Least privilege: two MySQL users

| User | Rights | Used for |
|---|---|---|
| `planetarium_app` | `SELECT, INSERT, UPDATE, DELETE` on `planetarium.*` | everything the app does |
| `planetarium_migrator` | `ALL` on `planetarium.*` (no other databases, no `GRANT OPTION`) | the EF Core migrations at startup |

Script: `docs/sql/security.sql`. `deploy/compose.yaml` creates both users on MySQL's first start.
If an injection hole ever slipped through, the app's own user still couldn't `DROP`, `ALTER` or
`CREATE` tables, create users or read other databases: MySQL refuses with error 1142.
`MySqlPrivilegeTests` checks this, and checks that the app (demo data, reports through the view,
adding and deleting a system) still works as that user.

Why two users and not one: the app changes the schema only when it starts after an update. Running
the whole web app with `ALTER`/`DROP` rights for that is more power than it needs.
Other choices:
- Root is never used by the app; its password is random (`MYSQL_RANDOM_ROOT_PASSWORD`).
- MySQL is only on Docker's internal `backend` network, so `'%'` as host means "any container on that
  network". No other machine can reach it.
- Considered and dropped: a read-only report user with `SELECT` on the view only. The app doesn't
  need one.

### 3. Referential integrity: the database keeps the data consistent

Every relation is a foreign key, so the database itself refuses orphans. The `ON DELETE` rule says
what happens to the child rows when a parent row is deleted:

| Rule | Where | Why |
|---|---|---|
| `CASCADE` | worlds, jobs and backup schedules of an instance; copies of a backup; deliveries of an event; a schedule's destinations | They only mean something with their parent. Deleting a system deletes its worlds. |
| `SET NULL` | `backups.instance_id`/`world_id`/`job_id`, `events.instance_id`/`job_id` | History must outlive what it is about: a backup of a deleted system can still be restored, and the event log keeps its entries. The name is copied onto the row (`instance_name`) so it still reads well. |
| `RESTRICT` | secrets (licence keys, admin keys, destination credentials), licences used by an instance, a destination still in use, the launch world | Deleting these by accident would break something that still uses them. The app must clear or move the reference first. |

More rules the database enforces, not the app:
- **Composite foreign key** `(id, launch_world_id) -> worlds (instance_id, id)`: a system can only
  launch one of its own worlds. A plain key would only check that the world exists.
- **Unique keys**: service names, licence labels, a world's Foundry id per system, backup file names.
- **CHECK constraints**: enum columns only accept known values (`ck_jobs_status`, ...), sizes are
  `>= 0`, a job can't finish before it started.
- **Transactions**: deleting a system clears its launch world and deletes the row in one
  transaction. Loading or removing the demo data is one transaction too: all or nothing.

## Trade-offs and risks

## What I learned

## What I would do differently
