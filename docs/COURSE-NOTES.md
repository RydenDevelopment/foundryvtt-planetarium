# Course notes: where the SQL is and how to run it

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

The schema itself (CREATE TABLE etc.) is in `docs/sql/mysql-schema.sql`; the design behind it is in
[DATA-MODEL.md](DATA-MODEL.md).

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
- Every INSERT is followed by `SELECT LAST_INSERT_ID();` on the same connection to get the new id.
