CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);

BEGIN TRANSACTION;
CREATE TABLE "instances" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_instances" PRIMARY KEY AUTOINCREMENT,
    "name" TEXT NOT NULL,
    "service_name" TEXT NOT NULL,
    "hostname" TEXT NULL,
    "foundry_version" TEXT NULL,
    "mode" TEXT NOT NULL,
    "created_utc" TEXT NOT NULL
);

CREATE TABLE "worlds" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_worlds" PRIMARY KEY AUTOINCREMENT,
    "instance_id" INTEGER NOT NULL,
    "foundry_id" TEXT NOT NULL,
    "title" TEXT NOT NULL,
    "game_system" TEXT NULL,
    "is_active" INTEGER NOT NULL,
    "last_played_utc" TEXT NULL,
    CONSTRAINT "fk_worlds_instances" FOREIGN KEY ("instance_id") REFERENCES "instances" ("id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "ux_instances_service_name" ON "instances" ("service_name");

CREATE UNIQUE INDEX "ux_worlds_instance_foundry_id" ON "worlds" ("instance_id", "foundry_id");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261207090110_InitialCreate', '10.0.15');

COMMIT;

