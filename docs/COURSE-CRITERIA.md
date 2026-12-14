# Course criteria: where each one is met

<!-- Draft written by Claude on request (2026-12-14): check every row and reword it before handing in.
     The criteria are taken from the list in PROGRESS.md, not from the assignment text itself. -->

Each row names the criterion, where it is met in the repo, and how to show it in a demo.
Load the demo data first (**Settings > Course demo data**) so every page and query has rows to show.
How to run a query by hand is in [COURSE-NOTES.md](COURSE-NOTES.md).

## Database design

| Criterion | Where it is met | How to show it |
|---|---|---|
| ER diagram | [DATA-MODEL.md, step 3](DATA-MODEL.md#er-diagram): Mermaid diagram of all 14 tables with their primary and foreign keys and the cardinality of each relation | Open DATA-MODEL.md on GitHub, where the diagram renders |
| Tables, columns and types | [DATA-MODEL.md, step 4](DATA-MODEL.md#4-columns-and-types): every column with type, nullability and why; general rules (UTC `datetime(6)`, `varchar(20)` + `CHECK` instead of `ENUM`, `bigint` for sizes). Schema: [`docs/sql/mysql-schema.sql`](sql/mysql-schema.sql) | Show the general rules table, then one table's columns next to its `CREATE TABLE` |
| Keys and constraints | [DATA-MODEL.md, step 5](DATA-MODEL.md#5-keys-and-constraints): primary keys, 10 unique keys (e.g. `ux_instances_service_name`, `ux_worlds_instance_foundry_id`), 21 foreign keys with their `ON DELETE` rule, 16 `CHECK` constraints, and the composite key `fk_instances_launch_world` (a system can only launch one of its own worlds) | Test `Launch_world_of_another_instance_is_rejected_by_the_database` |
| 1:N relations | `instances` → `worlds`, `jobs`, `backup_schedules`; `licences` → `instances`; `backups` → `backup_copies` | ER diagram |
| M:N relations | Three junction tables: `backup_copies` (backups ↔ destinations, with path and status), `event_deliveries` (events ↔ notification targets, with time and status), `backup_schedule_destinations` (schedules ↔ destinations) | ER diagram; [DATA-MODEL.md step 4](DATA-MODEL.md#backup_copies-junction) |
| Normalisation | [DATA-MODEL.md, step 6](DATA-MODEL.md#6-normalisation-check): 1NF, 2NF and 3NF checked table by table, plus why the key/value tables (`secrets`, `settings`) are a deliberate choice | Walk through step 6 |
| Design reasoning | Each step of DATA-MODEL.md records the choice and the reason (what is stored vs read live, archiving with a nullable timestamp, real deletes that never cascade into licences or secrets, history kept with `SET NULL` and a copied name) | Pick two or three decisions and explain the alternatives you rejected |

## Test data

| Criterion | Where it is met | How to show it |
|---|---|---|
| Test data | [`docs/sql/seed.sql`](sql/seed.sql) fills all 14 tables with one story (six Foundry systems, Sept-Dec 2026, fixed dates). [`seed-remove.sql`](sql/seed-remove.sql) removes exactly those rows, children first. Both run in one transaction (`Demo/DemoData.cs`) | **Settings > Course demo data**: Load, then Remove. Test `Demo_data_loads_next_to_real_data_and_removes_only_itself` |

## SQL

All hand-written queries are in `src/Planetarium.Data/Repositories/Sql/Queries/`.

| Criterion | Where it is met | How to show it |
|---|---|---|
| CRUD | `Insert`, `GetById`, `GetPage`, `Update`, `Delete` for `instances`, `worlds`, `licences`, `secrets` and `settings` (`Instance.cs`, `World.cs`, ...), run by the shared `SqlRepository.cs` | **Systems**: New system / register (INSERT), the list (SELECT), Edit (UPDATE), Archive (UPDATE of `archived_utc`), Delete permanently (DELETE). Tests `Add_then_GetById_returns_the_instance`, `Update_changes_the_stored_values`, `Licences_use_the_generic_repository_end_to_end` |
| WHERE and LIKE | `InstanceQueries.Search`: `LIKE @Pattern ESCAPE '!'` on name, service name and hostname; the pattern is built in C# so `%` and `_` typed by the user match literally | Search box on **Systems**. Tests `Search_matches_name_service_name_or_hostname_ignoring_case`, `Search_treats_wildcards_and_quotes_as_plain_text` |
| Sorting | `InstanceQueries.Search`: `ORDER BY CASE WHEN @Sort = ... END` per column and direction, with `name, id` last for a stable order | Click the column headers on **Systems**. Test `Search_sorts_by_the_chosen_column_and_pages` |
| Paging | `LIMIT @Take OFFSET @Skip` in `Search`, `GetPage` and `EventQueries.Latest`; `SearchCount` / `Count` for the page count; page size capped at 200 in C# (`Paging.MaxPageSize`) | Pager on **Systems** and **Event log**. Tests `GetPage_clamps_page_and_page_size`, `Event_log_pages_newest_first_with_system_names` |
| JOINs | `InstanceQueries.Search`: `LEFT JOIN` licences, the launch world and worlds (a system may have none). The view joins five tables | Licence and launch world columns on **Systems**. Test `Search_joins_licence_and_launch_world_and_counts_worlds` |
| M:N in a query | `BackupQueries.ScheduleDestinations` (schedules ↔ destinations through `backup_schedule_destinations`); `VaultQueries.Keys` (three `LEFT JOIN`s, one per table that keeps a key, and a `NOT EXISTS` subquery that leaves out licence keys) | **Backups > Schedules** "Copies to" column; **Vault > Keys**. Tests `Backup_schedules_list_their_world_and_destinations`, `Vault_lists_secrets_with_what_uses_them`, `Keys_leave_out_licence_keys_and_the_foundry_login` |
| Derived tables | `EventQueries.EventsPerSystem` and `BackupQueries.Destinations` count in a derived table first so a join can't multiply rows; `VaultQueries.LicensedSystems` pages in a derived table | **Backups > Destinations**; test `Backup_destinations_count_copies_stored_size_and_schedules` |
| GROUP BY report | `BackupOverviewQueries.BackupsPerSystem` (`COUNT`, `SUM`, `AVG`, `MAX` per system, from the view) and `EventQueries.EventsPerSystem` (`COUNT(CASE WHEN ...)` per severity, failed alerts from a derived table) | **Event log > Reports**: pick a report, press Generate. Tests `Backups_per_system_groups_the_backup_overview_view`, `Events_per_system_counts_severities_and_failed_alerts` |
| VIEW | `v_backup_overview`: one row per backup with system, world, job status and copy counts; `LEFT JOIN`s and `COALESCE` so backups of deleted systems still show. Hand-written in the `BackupOverviewView` migration, in [`docs/sql/mysql-schema.sql`](sql/mysql-schema.sql) | `SELECT * FROM v_backup_overview ORDER BY created_utc DESC LIMIT 10;` in MySQL Workbench / DBeaver |
| Transactions | Deleting a system (`ClearLaunchWorld`, then `Delete`), deleting a world (`ClearAsLaunchWorld`, then `Delete`), loading or removing the demo data, adding or deleting a licence with its key, creating a system with its new keys, renaming a key (`INSERT ... SELECT`, then UPDATEs, then DELETE) | Tests `Delete_instance_with_a_launch_world_deletes_it_and_its_worlds`, `Delete_launch_world_clears_it_on_the_instance`, `A_licence_is_added_with_its_key_in_one_transaction`, `A_system_that_fails_to_insert_keeps_none_of_its_new_keys`, `Renaming_a_key_keeps_its_value_and_what_uses_it` |

## SQL from C#

| Criterion | Where it is met | How to show it |
|---|---|---|
| Explicit SQL run from C# | Every query is a C# raw string in `Queries/`; `SqlRepository.cs`, `SqlInstanceRepository.cs`, `SqlReportRepository.cs` and `SqlEventRepository.cs` run them. `Storage:QueryMode` = `Sql` switches the whole app to these queries; `Linq` runs the same operations through EF Core, and the tests run both modes against SQLite and MySQL | `src/Planetarium.Web/appsettings.json` → `"QueryMode": "Sql"`; [COURSE-NOTES.md](COURSE-NOTES.md#how-the-c-code-runs-a-query) |
| Parameterised SQL | Values are always sent as `@Name` parameters, never pasted into the SQL text. Every query has `// SET @Name = ...;` lines above it so it runs unchanged in a DB tool | Copy `InstanceQueries.Search` with its `SET` lines into MySQL Workbench and run it |

## Security

| Criterion | Where it is met | How to show it |
|---|---|---|
| SQL injection | Parameters everywhere; sorting with `CASE` on `@Sort` instead of building `ORDER BY` from user text; `LIKE ... ESCAPE '!'` | Type `'; DROP TABLE instances; --` in the Systems search box. Tests `Injection_attempts_are_stored_and_found_as_plain_text`, `Search_treats_wildcards_and_quotes_as_plain_text` |
| Least privilege | Two MySQL users in [`docs/sql/security.sql`](sql/security.sql): `planetarium_app` (`SELECT, INSERT, UPDATE, DELETE` only) runs the app, `planetarium_migrator` runs the migrations. Root is never used; MySQL is only on Docker's internal network | Tests `The_app_user_reads_and_writes_rows`, `The_app_user_cannot_change_the_schema_or_read_other_databases` (MySQL error 1142) |
| Referential integrity | Foreign keys with `CASCADE` (children that only mean something with their parent), `SET NULL` (history: backups, events) and `RESTRICT` (secrets, licences in use, destinations in use); the composite launch-world key; `CHECK` constraints | Tests `Delete_instance_also_deletes_its_worlds`, `A_licence_or_secret_in_use_cannot_be_deleted` |
| Encrypted secrets | `secrets.value_encrypted` holds only ciphertext (ASP.NET Core Data Protection); the key ring is in Planetarium's data volume, not the database. Values are never selected for lists | Vault: add a key, then `SELECT name, value_encrypted FROM secrets;` shows `CfDJ8...`. Test `Secret_values_are_stored_encrypted_and_read_back_in_plain_text` |

The written explanation of the first three is in [REFLECTION.md](../REFLECTION.md#security-course-criterion-13)
(a draft to be rewritten in my own words).

## Known limitations

| Limitation | Why, and what it means |
|---|---|
| MySQL and the SQL query mode are temporary | They are there for the course. Afterwards the `Sql` mode is removed and the app moves to SQLite, so both modes are kept equal by the same tests until then |
| Nine tables are filled only by the test data | The app writes `instances`, `worlds`, `licences`, `secrets` and `settings`. `jobs`, `events`, `event_deliveries`, `backups`, `backup_copies`, `backup_destinations`, `backup_schedules`, `backup_schedule_destinations` and `notification_targets` have their schema, constraints and queries, but taking backups and sending alerts come in later versions. Until then the Backups pages and the Event log show the demo data |
| Demo secrets can't be read | `seed.sql` stores `DEMO-NOT-A-REAL-SECRET` instead of ciphertext, because encrypted values only work with the key ring they were made with. The demo licences and keys list fine, but their values can't be read or used |
| Secrets depend on the key ring | The encryption keys are in Planetarium's data volume, not in the database. A database restored without the same key ring can't read its secrets, which then have to be set again. The two must be backed up together |
| `secrets` and `settings` are key/value tables | A deliberate choice (DATA-MODEL step 6): each row is one value, so the database can't check the type or meaning of a value; the C# code does |
| Renaming a key copies its row | A key's name is the primary key other tables point at. Rather than adding `ON UPDATE CASCADE` to four foreign keys, a rename inserts a copy under the new name, moves the references and deletes the old row, all in one transaction |
| No admin user name for Foundry 14 | Foundry 14 can require a user name as well as the admin key, but the `felddy/foundryvtt` image rewrites Foundry's options on every start and has no setting for it. Servers use the admin key only |

## Running the tests

```powershell
dotnet test
```

Runs every test on SQLite in both query modes. To run them on MySQL too, set `PLANETARIUM_TEST_MYSQL`
first (see CONTRIBUTING.md); the privilege tests only run on MySQL.
