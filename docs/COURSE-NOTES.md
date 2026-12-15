# Course notes: where the SQL is and how to run it

Which file, query and test meets each course criterion: [COURSE-CRITERIA.md](COURSE-CRITERIA.md).

Planetarium can run every database query as hand-written SQL (for the course) or as EF Core LINQ.
The switch is `Storage:QueryMode` in `src/Planetarium.Web/appsettings.json`:

```json
"Storage": { "Provider": "MySql", "QueryMode": "Sql" }
```

## Where to find the SQL
Everything for the SQL mode is in `src/Planetarium.Data/Repositories/Sql/`.
The SQL itself is in its `Queries` folder, one file per table:

| File | Contents |
|---|---|
| `Queries/Instance.cs` | Queries for the `instances` table (class `InstanceQueries`) |
| `Queries/World.cs` | Queries for the `worlds` table (class `WorldQueries`) |
| `Queries/Licence.cs` | Queries for the `licences` table (class `LicenceQueries`) |
| `Queries/Secret.cs` | Queries for the `secrets` table (class `SecretQueries`) |
| `Queries/Vault.cs` | The Vault page: licences with the systems using them, keys with what uses them (class `VaultQueries`) |
| `Queries/Backup.cs` | The Backups page: history from the view, schedules, destinations (class `BackupQueries`) |
| `Queries/ITableQueries.cs` | The six queries every table has: `GetById`, `GetPage`, `Count`, `Insert`, `Update`, `Delete` |
| `SqlRepository.cs` | Runs a table's six queries for any entity (the shared CRUD) |
| `SqlInstanceRepository.cs`, `SqlWorldRepository.cs` | Extra queries and transactions for instances and worlds |
| `SqlDialect.cs` | The only statement that differs per database (`SELECT LAST_INSERT_ID();` on MySQL) |

### How the C# code runs a query
The SQL is never generated: every statement is written by hand in a `Queries` file. `SqlRepository.cs`
only runs it. It finds each `@Name` in the SQL and sends the value of the entity's property with the
same name as a **parameter** (for example `@FoundryVersion` gets `instance.FoundryVersion`). Values are
never pasted into the SQL text, which is what protects against SQL injection. Paging uses `@Skip` and
`@Take` (`LIMIT @Take OFFSET @Skip`), and a page is never larger than 200 rows.

Security (privileges, SQL injection, referential integrity): the users and grants are in
[sql/security.sql](sql/security.sql), the reasoning in [REFLECTION.md](../REFLECTION.md#security-course-criterion-13).

The schema itself (CREATE TABLE etc.) is in `docs/sql/mysql-schema.sql`; the design behind it is in
[DATA-MODEL.md](DATA-MODEL.md).

## Test data (seed)
`docs/sql/seed.sql` fills all 14 tables with a realistic story: a home server running six Foundry
systems (Rime of the Frostmaiden, Curse of Strahd, Waterdeep: Dragon Heist, Kingmaker, One-shots and the
archived Tomb of Annihilation) from September to December 2026. It has 11 worlds, two licences that are
each shared by two systems, weekly backups to a NAS and Backblaze B2 (77 backups, 107 copies, 82 jobs),
one failed backup, a failed upload, events and the alerts sent for them, and one backup kept from a
deleted system. All dates are fixed, so the reports give the same numbers every time.

- Load and remove it in Planetarium under **Settings > Course demo data**, or run `seed.sql` and
  `seed-remove.sql` by hand. Each runs in one transaction: if a statement fails, nothing is kept.
- The demo rows use fixed ids from 1001, `demo/` secrets and `demo-` service names, so they sit next to
  real data, and `seed-remove.sql` deletes exactly those rows (children first, in foreign-key order).
- The INSERT order follows the foreign keys: secrets, licences, instances, worlds, then the launch world
  is set with an UPDATE (it points at a world of the same system, which must exist first).
- Secret values are placeholders, never real keys. Demo systems have no Foundry container.

## The view and the reports (GROUP BY)
Shown in Planetarium under **Event log > Reports**: pick a report, press Generate.

- **View `v_backup_overview`:** one row per backup with its system, world, job status and how many of
  its copies are Verified, Copied, Pending or Failed. It joins `backups`, `instances`, `worlds`, `jobs`
  and `backup_copies` with LEFT JOINs, so a backup whose system was deleted still shows (under the name
  it was made under, via `COALESCE`). EF never creates views, so the `CREATE VIEW` is hand-written in
  the `BackupOverviewView` migration (the same SQL for MySQL and SQLite) and is in `docs/sql/*-schema.sql`.
  Try it: `SELECT * FROM v_backup_overview ORDER BY created_utc DESC LIMIT 10;`
- **Backups per system** (`Queries/BackupOverview.cs`): reads the view and groups by system with
  `COUNT`, `SUM`, `AVG` and `MAX`, largest total first.
- **Events per system** (`Queries/Event.cs`): groups `events` by system and counts each severity with
  `COUNT(CASE WHEN ... THEN 1 END)` (COUNT skips NULL). Failed alerts come from a derived table that
  counts them per event first, so the join doesn't repeat event rows.
- Both run from C# in the Sql mode (`SqlReportRepository`) and in the Linq mode (`LinqReportRepository`,
  which reads the view as a keyless entity); the tests check that both give the same numbers.

## The Vault and Backups pages (JOINs, M:N, derived tables)
The Vault adds, renames and deletes licences and keys; the Backups sections are read-only lists of the demo data.

- **Licences** (`VaultQueries.Licences` + `LicensedSystems`): a page of licences, then the systems that use
  them. The second query picks the same page of licences again in a derived table
  (`JOIN (SELECT id FROM licences ORDER BY label, id LIMIT @Take OFFSET @Skip) p`), so it reads only
  those licences' systems. A licence with two or more systems is shown as Shared.
- **Keys** (`VaultQueries.Keys`): every key with one `LEFT JOIN` per table that keeps a key in it (instances,
  destinations, notification targets). Those columns are `UNIQUE`, so a key matches at most one row per
  table and no row is repeated; `CASE` names the table that matched and `COALESCE` its label. Licence keys
  are left out with `WHERE NOT EXISTS (SELECT 1 FROM licences ...)` (the Licences section has them), and so
  is the foundryvtt.com login (its own section). The value is never selected. `VaultQueries.Secrets` lists
  every secret with a fourth join on licences; only the tests use it.
- **History** (`BackupQueries.History`): the view, newest first, with an optional system filter
  (`WHERE @System IS NULL OR instance_name = @System`).
- **Schedules** (`BackupQueries.Schedules` + `ScheduleDestinations`): the M:N between schedules and
  destinations through `backup_schedule_destinations`, paged like the licences.
- **Destinations** (`BackupQueries.Destinations`): `GROUP BY` with copies, failed copies and stored size.
  The number of schedules comes from a derived table: joining `backup_schedule_destinations` directly
  would repeat each copy row once per schedule and multiply every count.

## Running a query in MySQL Workbench / DBeaver
Each query is a plain SQL string between `"""` markers, with `@Name` parameters.
In MySQL, `@Name` is also a session variable, so:

1. Copy the `// SET ...` lines above the query, remove the `//`, and run them.
2. Copy the SQL between the `"""` markers and run it unchanged.

Example, from `InstanceQueries.GetById`:

```sql
SET @Id = 1;

SELECT id, name, service_name, hostname, foundry_version, mode, created_utc
FROM instances
WHERE id = @Id;
```

## Connecting to the dev database
Start MySQL with `docker compose -f compose.dev.yaml up -d` (after copying `.env.example` to `.env`).
Connect to `127.0.0.1:3306`, database `planetarium`, user and password from `.env`.

## Transactions
These operations run several statements in one transaction:
- Deleting an instance: `InstanceQueries.ClearLaunchWorld`, then `Delete`. The worlds, jobs and backup
  schedules are then removed by `ON DELETE CASCADE`; backups and events keep their rows (`SET NULL`).
- Deleting a world: `WorldQueries.ClearAsLaunchWorld`, then `Delete`.
- Adding a licence (Vault): `SecretQueries.Insert` for its key, `LicenceQueries.Insert`, then the new id
  (`SqlVaultRepository.AddLicenceAsync`). If the label is taken, the licence INSERT fails and the
  secret inserted just before it is rolled back too.
- Deleting a licence (Vault): `VaultQueries.LicenceKeySecret` to find its key, `LicenceQueries.Delete`,
  then `SecretQueries.Delete`. While a system uses the licence, the DELETE is refused by the
  `ON DELETE RESTRICT` foreign key and nothing is deleted.
- Renaming a key (Vault): `VaultQueries.CopyKey` inserts the row under the new name (`INSERT ... SELECT`),
  the four `Move...References` UPDATEs point instances, licences, backup destinations and notification
  targets at it, then `SecretQueries.Delete` removes the old row. The name is the primary key, so this
  replaces an `ON UPDATE CASCADE` without changing the schema; a taken name fails on the first INSERT.
- Creating a system with new keys (New system): the new admin key's secret, the new licence's secret and
  the licence, then the instance pointing at them (`SqlInstanceRepository.AddWithKeysAsync`). A failed
  INSERT (a taken name) keeps none of them.
- The page turns the database's refusals into sentences: `DbConstraint` recognises a duplicate key (MySQL
  1062) and a foreign key (MySQL 1451/1452) and the SQLite equivalents. The database enforces the
  rules; the C# code only names them.
- Every INSERT is followed by `SELECT LAST_INSERT_ID();` on the same connection to get the new id.
