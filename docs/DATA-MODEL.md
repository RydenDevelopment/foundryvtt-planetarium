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
foreign key. It holds only what Planetarium needs to identify the world: the instance it belongs to and
Foundry's world id. Title, game system, size and similar details are read live from Foundry.
