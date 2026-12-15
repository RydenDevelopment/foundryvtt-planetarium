# Course project

The documents for the database course. The application itself is described in the
[main README](../README.md), and [INSTALLATION.md](../INSTALLATION.md) covers how to run it.

| Read | For |
|---|---|
| [REFLECTION.md](REFLECTION.md) | My reflection: choices, security, trade-offs and what I learned |
| [DATA-MODEL.md](DATA-MODEL.md) | The database design: ER diagram, tables, keys, normalisation, design choices and known limitations |
| [COURSE-NOTES.md](COURSE-NOTES.md) | Where the SQL is in the code, how to run a query by hand, the test data and the transactions |

| SQL script | Contents |
|---|---|
| [sql/mysql-schema.sql](sql/mysql-schema.sql) | The MySQL schema: tables, constraints and the view |
| [sql/sqlite-schema.sql](sql/sqlite-schema.sql) | The same schema for SQLite |
| [sql/seed.sql](sql/seed.sql), [sql/seed-remove.sql](sql/seed-remove.sql) | Add and remove the test data |
| [sql/security.sql](sql/security.sql) | The two MySQL users and their permissions |

The hand-written queries are in
[`src/Planetarium.Data/Repositories/Sql/Queries/`](../src/Planetarium.Data/Repositories/Sql/Queries/).
