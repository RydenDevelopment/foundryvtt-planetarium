# Reflection

My own notes on the reasoning behind this project: why I chose what I chose, what I learned,
and what I would do differently.

## Why this project

The problem I wanted to solve was how to organise my roleplaying sessions in Foundry in a simple way.
At the moment I have one installation of Foundry, and it can only have one world active at a time. If a
world isn't the active one, nobody can access it.

With this solution I can easily spin up and administer multiple Foundry servers, choose which licence
each one uses and set the passwords to access them. It is mostly hands-off: the tool does the heavy
lifting of setting up a new instance of Foundry.

The tool is aimed at people who self-host Foundry, and specifically those who want to run multiple
worlds at the same time. There might be similar tools out there, but I didn't look into it. I usually
want to keep building on a tool and do more with it later, so it was easier to start from the beginning
and lay the foundation myself.

The project also suits a database course. The database isn't so complex that it becomes unmanageable,
but not so small that I would just be getting by easily. It came out of a real-world use case, and the
database reflects this with tables for backups, jobs and secure key storage.

I had another idea: an application for sensitive data, such as journals, that would stay on the user's
own computer. The course required MySQL, while that idea needed an SQLite file included with the
application. It wasn't feasible without major concessions to the design.

## Architecture choices

Blazor was my first choice because I'm primarily a C# developer, and I can read and understand the
frontend logic faster than with JavaScript. I have worked with JavaScript before, but I really like the
type safety in C#. With Blazor I get that without adding an extra layer like TypeScript.

The project is also easier to package, with a single entry point instead of a frontend talking to a
backend through an API. That makes communication between the application layers easier too. Packaging it
as a container was a conscious choice, so that it sits alongside the containers Foundry runs in. A
single compose file sets up the tool, which then starts more containers as needed. This makes the setup
much faster and less dependent on what kind of system it runs on.

Splitting the project gives a cleaner separation of layers. Web contains the frontend, Core handles the
business logic, Data handles storage access and Docker manages the Docker engine.

Since the focus is on the database, I used the repository pattern for data access. It defines an
interface for the CRUD operations, with a generic implementation that the entities share. When I need
more than a single entity, I can add specific implementations for joins and similar cases. The core code
doesn't know how the data is stored, so the database engine can be switched. That makes it possible to
move from a MySQL container to a simpler SQLite solution once the course is over.

The data access architecture was quite straightforward, and since I knew the switch between SQL engines
was coming, I could build that in from the start. The project was built code first, but with a clear
understanding of the database design before that. It wasn't a pure database-first approach: I worked out
the overall design of the database and then applied it through code first, rather than building out a few
tables at a time, which is more common in a purer code-first approach.

My usual approach is closer to that. As a software developer, I have agile working at the core of how I
plan things, which leaves room for change when it's needed. For another project I would probably go back
to it: build the tool, see what data I actually need to store, and repeat the process.

## Raw SQL vs LINQ

I added a LINQ implementation mostly because I'm more familiar with working code first, using LINQ as the
translator to get what I need from the tables, with C# classes representing them. The raw SQL queries are
there for the course, to show what real queries look like and how they are implemented in the project.
Once the project wraps up, I can go back to the tools in my tool belt that I know better.

Most of my experience writing SQL comes from working with WordPress and its MySQL database. It was mostly
limited to simpler queries such as selects and counts. Joins were rarer, and I mostly wrote them by trial
and error until I got the data I needed. LINQ came in when I moved from PHP to C#, where Entity Framework
lets me use C#'s built-in collection methods instead of writing SQL by hand.

As a developer, the easy answer for me is to use LINQ where it allows, and switch to SQL for more specific
use cases when the situation requires it. LINQ with Entity Framework also simplifies converting the data
when it is stored in or retrieved from the database, so I can focus on building the application rather
than managing the data.

I wouldn't say that LINQ hides anything from me when I work with the data, but having a raw query to
compare it with helps, because it shows what is actually sent to the database. It helps me see the
nuances, and what tools SQL offers if I need to write queries myself. Moving forward I will go back to
LINQ over raw SQL, mostly because of the speed it brings when building an application, and let database
administrators optimise queries when performance is a factor.

## MySQL vs SQLite

Using MySQL meant including another Docker image in the compose file, one I had to set up and connect to
for everything to work. This gives me confidence for later: if I want to add other tools as images, it
should be quite simple when the need arises.

Moving to SQLite is mostly about not relying on another service that has to be set up, kept working and,
in the long run, debugged if issues arise. SQLite is a single file that the application accesses, which
makes the setup much simpler. The amount of data being stored also isn't enough to warrant a fully fledged
database engine for this use case.

SQLite doesn't have any database users, just a connection string for accessing the data, which also reduces
the number of points where it could fail. Since the tool is self-hosted and should not be accessible from
outside the home network, the risk is considerably lower than for a system with multiple layers of
permissions and users.

Some specific code was needed to handle the differences in dialect between MySQL and SQLite. Since that
could be contained in each implementation behind an interface, it didn't affect the rest of the code.
Moving forward, I can easily switch to the more lightweight SQLite and know that the core application will
still work as expected.

If the tool grows, or has to be accessed from outside the network, a more robust solution with the security
MySQL can provide might be needed. Users in this case means the accounts that connect to the database, not
the people using the tool. In MySQL each connection can be limited to only the permissions it needs. MySQL
also handles larger amounts of data, so that might be a reason to switch back.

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
