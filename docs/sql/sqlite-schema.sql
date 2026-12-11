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

BEGIN TRANSACTION;
CREATE UNIQUE INDEX ux_worlds_instance_id_pre ON worlds (instance_id, id);

ALTER TABLE "worlds" ADD "archived_utc" TEXT NULL;

UPDATE instances SET foundry_version = '' WHERE foundry_version IS NULL;

ALTER TABLE "instances" ADD "admin_key_secret" TEXT NULL;

ALTER TABLE "instances" ADD "launch_world_id" INTEGER NULL;

ALTER TABLE "instances" ADD "licence_id" INTEGER NULL;

CREATE TABLE "backup_schedules" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_backup_schedules" PRIMARY KEY AUTOINCREMENT,
    "instance_id" INTEGER NOT NULL,
    "world_id" INTEGER NULL,
    "cron" TEXT NOT NULL,
    "keep_daily" INTEGER NOT NULL,
    "keep_weekly" INTEGER NOT NULL,
    "keep_monthly" INTEGER NOT NULL,
    "is_enabled" INTEGER NOT NULL,
    "last_run_utc" TEXT NULL,
    CONSTRAINT "ck_backup_schedules_keep" CHECK (keep_daily >= 0 AND keep_weekly >= 0 AND keep_monthly >= 0),
    CONSTRAINT "fk_backup_schedules_instances" FOREIGN KEY ("instance_id") REFERENCES "instances" ("id") ON DELETE CASCADE,
    CONSTRAINT "fk_backup_schedules_worlds" FOREIGN KEY ("instance_id", "world_id") REFERENCES "worlds" ("instance_id", "id") ON DELETE CASCADE
);

CREATE TABLE "jobs" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_jobs" PRIMARY KEY AUTOINCREMENT,
    "instance_id" INTEGER NULL,
    "type" TEXT NOT NULL,
    "triggered_by" TEXT NOT NULL,
    "status" TEXT NOT NULL,
    "queued_utc" TEXT NOT NULL,
    "started_utc" TEXT NULL,
    "finished_utc" TEXT NULL,
    "error_message" TEXT NULL,
    CONSTRAINT "ck_jobs_finished_after_started" CHECK (finished_utc IS NULL OR (started_utc IS NOT NULL AND finished_utc >= started_utc)),
    CONSTRAINT "ck_jobs_status" CHECK (status IN ('Queued', 'Running', 'Succeeded', 'Failed', 'Cancelled')),
    CONSTRAINT "ck_jobs_triggered_by" CHECK (triggered_by IN ('Schedule', 'User', 'System')),
    CONSTRAINT "ck_jobs_type" CHECK (type IN ('Backup', 'Restore', 'Clone', 'Start', 'Stop', 'Scan')),
    CONSTRAINT "fk_jobs_instances" FOREIGN KEY ("instance_id") REFERENCES "instances" ("id") ON DELETE CASCADE
);

CREATE TABLE "secrets" (
    "name" TEXT NOT NULL CONSTRAINT "PK_secrets" PRIMARY KEY,
    "value_encrypted" text NOT NULL,
    "updated_utc" TEXT NOT NULL
);

CREATE TABLE "settings" (
    "name" TEXT NOT NULL CONSTRAINT "PK_settings" PRIMARY KEY,
    "value" TEXT NOT NULL,
    "updated_utc" TEXT NOT NULL
);

CREATE TABLE "backups" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_backups" PRIMARY KEY AUTOINCREMENT,
    "instance_id" INTEGER NULL,
    "world_id" INTEGER NULL,
    "job_id" INTEGER NULL,
    "instance_name" TEXT NOT NULL,
    "world_title" TEXT NULL,
    "foundry_version" TEXT NOT NULL,
    "notes" TEXT NULL,
    "file_name" TEXT NOT NULL,
    "size_bytes" INTEGER NOT NULL,
    "sha256" TEXT NOT NULL,
    "created_utc" TEXT NOT NULL,
    CONSTRAINT "ck_backups_size" CHECK (size_bytes >= 0),
    CONSTRAINT "fk_backups_instances" FOREIGN KEY ("instance_id") REFERENCES "instances" ("id") ON DELETE SET NULL,
    CONSTRAINT "fk_backups_jobs" FOREIGN KEY ("job_id") REFERENCES "jobs" ("id") ON DELETE SET NULL,
    CONSTRAINT "fk_backups_worlds" FOREIGN KEY ("world_id") REFERENCES "worlds" ("id") ON DELETE SET NULL
);

CREATE TABLE "events" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_events" PRIMARY KEY AUTOINCREMENT,
    "occurred_utc" TEXT NOT NULL,
    "severity" TEXT NOT NULL,
    "type" TEXT NOT NULL,
    "message" TEXT NOT NULL,
    "instance_id" INTEGER NULL,
    "instance_name" TEXT NULL,
    "job_id" INTEGER NULL,
    CONSTRAINT "ck_events_severity" CHECK (severity IN ('Info', 'Warning', 'Error')),
    CONSTRAINT "fk_events_instances" FOREIGN KEY ("instance_id") REFERENCES "instances" ("id") ON DELETE SET NULL,
    CONSTRAINT "fk_events_jobs" FOREIGN KEY ("job_id") REFERENCES "jobs" ("id") ON DELETE SET NULL
);

CREATE TABLE "backup_destinations" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_backup_destinations" PRIMARY KEY AUTOINCREMENT,
    "name" TEXT NOT NULL,
    "kind" TEXT NOT NULL,
    "location" TEXT NOT NULL,
    "credentials_secret" TEXT NULL,
    "is_enabled" INTEGER NOT NULL,
    CONSTRAINT "ck_backup_destinations_kind" CHECK (kind IN ('Local', 'Rclone')),
    CONSTRAINT "fk_backup_destinations_secrets" FOREIGN KEY ("credentials_secret") REFERENCES "secrets" ("name") ON DELETE RESTRICT
);

CREATE TABLE "licences" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_licences" PRIMARY KEY AUTOINCREMENT,
    "label" TEXT NOT NULL,
    "key_secret" TEXT NOT NULL,
    "created_utc" TEXT NOT NULL,
    CONSTRAINT "fk_licences_secrets" FOREIGN KEY ("key_secret") REFERENCES "secrets" ("name") ON DELETE RESTRICT
);

CREATE TABLE "notification_targets" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_notification_targets" PRIMARY KEY AUTOINCREMENT,
    "name" TEXT NOT NULL,
    "kind" TEXT NOT NULL,
    "target_secret" TEXT NOT NULL,
    "min_severity" TEXT NOT NULL,
    "is_enabled" INTEGER NOT NULL,
    CONSTRAINT "ck_notification_targets_kind" CHECK (kind IN ('Discord', 'Ntfy', 'Email')),
    CONSTRAINT "ck_notification_targets_min_severity" CHECK (min_severity IN ('Info', 'Warning', 'Error')),
    CONSTRAINT "fk_notification_targets_secrets" FOREIGN KEY ("target_secret") REFERENCES "secrets" ("name") ON DELETE RESTRICT
);

CREATE TABLE "backup_copies" (
    "backup_id" INTEGER NOT NULL,
    "destination_id" INTEGER NOT NULL,
    "path" TEXT NOT NULL,
    "status" TEXT NOT NULL,
    "copied_utc" TEXT NULL,
    "verified_utc" TEXT NULL,
    CONSTRAINT "PK_backup_copies" PRIMARY KEY ("backup_id", "destination_id"),
    CONSTRAINT "ck_backup_copies_copied" CHECK (status NOT IN ('Copied', 'Verified') OR copied_utc IS NOT NULL),
    CONSTRAINT "ck_backup_copies_status" CHECK (status IN ('Pending', 'Copied', 'Verified', 'Failed')),
    CONSTRAINT "ck_backup_copies_verified" CHECK (status <> 'Verified' OR verified_utc IS NOT NULL),
    CONSTRAINT "fk_backup_copies_backups" FOREIGN KEY ("backup_id") REFERENCES "backups" ("id") ON DELETE CASCADE,
    CONSTRAINT "fk_backup_copies_destinations" FOREIGN KEY ("destination_id") REFERENCES "backup_destinations" ("id") ON DELETE RESTRICT
);

CREATE TABLE "backup_schedule_destinations" (
    "schedule_id" INTEGER NOT NULL,
    "destination_id" INTEGER NOT NULL,
    CONSTRAINT "PK_backup_schedule_destinations" PRIMARY KEY ("schedule_id", "destination_id"),
    CONSTRAINT "fk_backup_schedule_destinations_destinations" FOREIGN KEY ("destination_id") REFERENCES "backup_destinations" ("id") ON DELETE RESTRICT,
    CONSTRAINT "fk_backup_schedule_destinations_schedules" FOREIGN KEY ("schedule_id") REFERENCES "backup_schedules" ("id") ON DELETE CASCADE
);

CREATE TABLE "event_deliveries" (
    "event_id" INTEGER NOT NULL,
    "target_id" INTEGER NOT NULL,
    "status" TEXT NOT NULL,
    "attempts" INTEGER NOT NULL,
    "sent_utc" TEXT NULL,
    "error_message" TEXT NULL,
    CONSTRAINT "PK_event_deliveries" PRIMARY KEY ("event_id", "target_id"),
    CONSTRAINT "ck_event_deliveries_attempts" CHECK (attempts >= 0),
    CONSTRAINT "ck_event_deliveries_status" CHECK (status IN ('Pending', 'Sent', 'Failed')),
    CONSTRAINT "fk_event_deliveries_events" FOREIGN KEY ("event_id") REFERENCES "events" ("id") ON DELETE CASCADE,
    CONSTRAINT "fk_event_deliveries_targets" FOREIGN KEY ("target_id") REFERENCES "notification_targets" ("id") ON DELETE CASCADE
);

CREATE INDEX "ix_instances_id_launch_world_id" ON "instances" ("id", "launch_world_id");

CREATE INDEX "ix_instances_licence_id" ON "instances" ("licence_id");

CREATE UNIQUE INDEX "ux_instances_admin_key_secret" ON "instances" ("admin_key_secret");

CREATE INDEX "ix_backup_copies_destination_id" ON "backup_copies" ("destination_id");

CREATE UNIQUE INDEX "ux_backup_destinations_credentials_secret" ON "backup_destinations" ("credentials_secret");

CREATE UNIQUE INDEX "ux_backup_destinations_name" ON "backup_destinations" ("name");

CREATE INDEX "ix_backup_schedule_destinations_destination_id" ON "backup_schedule_destinations" ("destination_id");

CREATE INDEX "ix_backup_schedules_instance_id_world_id" ON "backup_schedules" ("instance_id", "world_id");

CREATE INDEX "ix_backups_created_utc" ON "backups" ("created_utc");

CREATE INDEX "ix_backups_instance_id" ON "backups" ("instance_id");

CREATE INDEX "ix_backups_job_id" ON "backups" ("job_id");

CREATE INDEX "ix_backups_world_id" ON "backups" ("world_id");

CREATE UNIQUE INDEX "ux_backups_file_name" ON "backups" ("file_name");

CREATE INDEX "ix_event_deliveries_target_id" ON "event_deliveries" ("target_id");

CREATE INDEX "ix_events_instance_id" ON "events" ("instance_id");

CREATE INDEX "ix_events_job_id" ON "events" ("job_id");

CREATE INDEX "ix_events_occurred_utc" ON "events" ("occurred_utc");

CREATE INDEX "ix_jobs_instance_id" ON "jobs" ("instance_id");

CREATE UNIQUE INDEX "ux_licences_key_secret" ON "licences" ("key_secret");

CREATE UNIQUE INDEX "ux_licences_label" ON "licences" ("label");

CREATE UNIQUE INDEX "ux_notification_targets_name" ON "notification_targets" ("name");

CREATE UNIQUE INDEX "ux_notification_targets_target_secret" ON "notification_targets" ("target_secret");

CREATE TABLE "ef_temp_worlds" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_worlds" PRIMARY KEY AUTOINCREMENT,
    "archived_utc" TEXT NULL,
    "foundry_id" TEXT NOT NULL,
    "instance_id" INTEGER NOT NULL,
    "title" TEXT NOT NULL,
    CONSTRAINT "ux_worlds_instance_id" UNIQUE ("instance_id", "id"),
    CONSTRAINT "fk_worlds_instances" FOREIGN KEY ("instance_id") REFERENCES "instances" ("id") ON DELETE CASCADE
);

INSERT INTO "ef_temp_worlds" ("id", "archived_utc", "foundry_id", "instance_id", "title")
SELECT "id", "archived_utc", "foundry_id", "instance_id", "title"
FROM "worlds";

CREATE TABLE "ef_temp_instances" (
    "id" INTEGER NOT NULL CONSTRAINT "PK_instances" PRIMARY KEY,
    "admin_key_secret" TEXT NULL,
    "created_utc" TEXT NOT NULL,
    "foundry_version" TEXT NOT NULL,
    "hostname" TEXT NULL,
    "launch_world_id" INTEGER NULL,
    "licence_id" INTEGER NULL,
    "mode" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "service_name" TEXT NOT NULL,
    CONSTRAINT "ck_instances_mode" CHECK (mode IN ('Dedicated', 'Rotating')),
    CONSTRAINT "fk_instances_launch_world" FOREIGN KEY ("id", "launch_world_id") REFERENCES "worlds" ("instance_id", "id") ON DELETE RESTRICT,
    CONSTRAINT "fk_instances_licences" FOREIGN KEY ("licence_id") REFERENCES "licences" ("id") ON DELETE RESTRICT,
    CONSTRAINT "fk_instances_secrets" FOREIGN KEY ("admin_key_secret") REFERENCES "secrets" ("name") ON DELETE RESTRICT
);

INSERT INTO "ef_temp_instances" ("id", "admin_key_secret", "created_utc", "foundry_version", "hostname", "launch_world_id", "licence_id", "mode", "name", "service_name")
SELECT "id", "admin_key_secret", "created_utc", "foundry_version", "hostname", "launch_world_id", "licence_id", "mode", "name", "service_name"
FROM "instances";

COMMIT;

PRAGMA foreign_keys = 0;

BEGIN TRANSACTION;
DROP TABLE "worlds";

ALTER TABLE "ef_temp_worlds" RENAME TO "worlds";

DROP TABLE "instances";

ALTER TABLE "ef_temp_instances" RENAME TO "instances";

COMMIT;

PRAGMA foreign_keys = 1;

BEGIN TRANSACTION;
CREATE UNIQUE INDEX "ux_worlds_instance_foundry_id" ON "worlds" ("instance_id", "foundry_id");

CREATE INDEX "ix_instances_id_launch_world_id" ON "instances" ("id", "launch_world_id");

CREATE INDEX "ix_instances_licence_id" ON "instances" ("licence_id");

CREATE UNIQUE INDEX "ux_instances_admin_key_secret" ON "instances" ("admin_key_secret");

CREATE UNIQUE INDEX "ux_instances_service_name" ON "instances" ("service_name");

COMMIT;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261210153252_DataModelV1', '10.0.15');

BEGIN TRANSACTION;
ALTER TABLE "instances" ADD "archived_utc" TEXT NULL;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261211142940_InstanceArchive', '10.0.15');

COMMIT;

BEGIN TRANSACTION;
CREATE VIEW v_backup_overview AS
SELECT b.id AS backup_id,
       b.created_utc,
       b.instance_id,
       COALESCE(i.name, b.instance_name) AS instance_name,
       b.world_id,
       COALESCE(w.title, b.world_title) AS world_title,
       b.foundry_version,
       b.notes,
       b.file_name,
       b.size_bytes,
       j.status AS job_status,
       j.triggered_by,
       COUNT(c.backup_id) AS copies,
       COUNT(CASE WHEN c.status = 'Verified' THEN 1 END) AS verified_copies,
       COUNT(CASE WHEN c.status = 'Copied' THEN 1 END) AS copied_copies,
       COUNT(CASE WHEN c.status = 'Pending' THEN 1 END) AS pending_copies,
       COUNT(CASE WHEN c.status = 'Failed' THEN 1 END) AS failed_copies
FROM backups b
LEFT JOIN instances i ON i.id = b.instance_id
LEFT JOIN worlds w ON w.id = b.world_id
LEFT JOIN jobs j ON j.id = b.job_id
LEFT JOIN backup_copies c ON c.backup_id = b.id
GROUP BY b.id, b.created_utc, b.instance_id, i.name, b.instance_name, b.world_id, w.title,
         b.world_title, b.foundry_version, b.notes, b.file_name, b.size_bytes, j.status,
         j.triggered_by;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261211162531_BackupOverviewView', '10.0.15');

COMMIT;

