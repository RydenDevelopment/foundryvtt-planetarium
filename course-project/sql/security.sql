-- Planetarium: MySQL users and privileges (least privilege).
-- Run as root (or another user with CREATE USER and GRANT OPTION).
--
-- Two users:
--   planetarium_migrator  owns the database: may create, change and drop tables and views.
--                         Used only to apply the EF Core migrations when the app starts
--                         (ConnectionStrings:MySqlMigrations).
--   planetarium_app       what the app runs as (ConnectionStrings:MySql): may only read and
--                         write rows. Even if an attacker got SQL through to the database as
--                         this user, DROP TABLE, ALTER TABLE or CREATE USER would be refused.
--
-- deploy/compose.yaml creates both on MySQL's first start (MYSQL_USER plus an init script),
-- so a new install needs nothing from this file. Use it to set up an existing database by
-- hand, or to show the privileges in a DB tool.
-- Replace the passwords. '%' = any host; MySQL is only reachable on Docker's internal
-- backend network, so no other machine can connect.


-- 1. Create the users ---------------------------------------------------------------------

CREATE USER IF NOT EXISTS 'planetarium_migrator'@'%' IDENTIFIED BY 'change-me-migrator';
CREATE USER IF NOT EXISTS 'planetarium_app'@'%' IDENTIFIED BY 'change-me-app';

-- Upgrading a database from Planetarium 0.1.0, which had one user 'planetarium' with all
-- rights: rename it instead of creating the migrator (it keeps its password and grants),
-- then create only planetarium_app above.
-- RENAME USER 'planetarium'@'%' TO 'planetarium_migrator'@'%';


-- 2. Grant privileges ---------------------------------------------------------------------

-- The migrator owns the schema: tables, indexes, foreign keys, the view and EF Core's
-- __EFMigrationsHistory table.
GRANT ALL PRIVILEGES ON planetarium.* TO 'planetarium_migrator'@'%';

-- The app: rows only. No CREATE, ALTER, DROP, INDEX, REFERENCES, CREATE VIEW or GRANT OPTION.
-- SELECT also covers the view v_backup_overview: it runs with its definer's rights
-- (SQL SECURITY DEFINER, the migrator that created it).
GRANT SELECT, INSERT, UPDATE, DELETE ON planetarium.* TO 'planetarium_app'@'%';


-- 3. Check ----------------------------------------------------------------------------------

SHOW GRANTS FOR 'planetarium_migrator'@'%';
-- GRANT USAGE ON *.* TO `planetarium_migrator`@`%`
-- GRANT ALL PRIVILEGES ON `planetarium`.* TO `planetarium_migrator`@`%`

SHOW GRANTS FOR 'planetarium_app'@'%';
-- GRANT USAGE ON *.* TO `planetarium_app`@`%`
-- GRANT SELECT, INSERT, UPDATE, DELETE ON `planetarium`.* TO `planetarium_app`@`%`

-- Sign in as planetarium_app and try (each is refused with error 1142, "command denied"):
--   DROP TABLE planetarium.instances;
--   ALTER TABLE planetarium.instances ADD COLUMN x int;
--   CREATE TABLE planetarium.x (id int);
--   SELECT * FROM mysql.user;
-- while ordinary work still runs:
--   SELECT name FROM planetarium.instances ORDER BY name LIMIT 5;


-- 4. Taking a right away again (example) -------------------------------------------------------

-- If the app should never delete rows itself (e.g. a read-and-insert-only reporting user):
-- REVOKE DELETE ON planetarium.* FROM 'planetarium_app'@'%';
-- Planetarium does need DELETE (removing systems, demo data), so it is not revoked here.
