CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (
    `MigrationId` varchar(150) NOT NULL,
    `ProductVersion` varchar(32) NOT NULL,
    PRIMARY KEY (`MigrationId`)
);

START TRANSACTION;
CREATE TABLE `instances` (
    `id` int NOT NULL AUTO_INCREMENT,
    `name` varchar(200) NOT NULL,
    `service_name` varchar(63) NOT NULL,
    `hostname` varchar(253) NULL,
    `foundry_version` varchar(20) NULL,
    `mode` varchar(20) NOT NULL,
    `created_utc` datetime(6) NOT NULL,
    PRIMARY KEY (`id`)
);

CREATE TABLE `worlds` (
    `id` int NOT NULL AUTO_INCREMENT,
    `instance_id` int NOT NULL,
    `foundry_id` varchar(100) NOT NULL,
    `title` varchar(200) NOT NULL,
    `game_system` varchar(100) NULL,
    `is_active` tinyint(1) NOT NULL,
    `last_played_utc` datetime(6) NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_worlds_instances` FOREIGN KEY (`instance_id`) REFERENCES `instances` (`id`) ON DELETE CASCADE
);

CREATE UNIQUE INDEX `ux_instances_service_name` ON `instances` (`service_name`);

CREATE UNIQUE INDEX `ux_worlds_instance_foundry_id` ON `worlds` (`instance_id`, `foundry_id`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261207090106_InitialCreate', '10.0.15');

ALTER TABLE `worlds` DROP COLUMN `game_system`;

ALTER TABLE `worlds` DROP COLUMN `is_active`;

ALTER TABLE `worlds` DROP COLUMN `last_played_utc`;

ALTER TABLE `worlds` ADD `archived_utc` datetime(6) NULL;

UPDATE instances SET foundry_version = '' WHERE foundry_version IS NULL;

ALTER TABLE `instances` MODIFY `foundry_version` varchar(20) NOT NULL;

ALTER TABLE `instances` ADD `admin_key_secret` varchar(100) NULL;

ALTER TABLE `instances` ADD `launch_world_id` int NULL;

ALTER TABLE `instances` ADD `licence_id` int NULL;

ALTER TABLE `worlds` ADD CONSTRAINT `ux_worlds_instance_id` UNIQUE (`instance_id`, `id`);

CREATE TABLE `backup_schedules` (
    `id` int NOT NULL AUTO_INCREMENT,
    `instance_id` int NOT NULL,
    `world_id` int NULL,
    `cron` varchar(100) NOT NULL,
    `keep_daily` smallint NOT NULL,
    `keep_weekly` smallint NOT NULL,
    `keep_monthly` smallint NOT NULL,
    `is_enabled` tinyint(1) NOT NULL,
    `last_run_utc` datetime(6) NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_backup_schedules_keep` CHECK (keep_daily >= 0 AND keep_weekly >= 0 AND keep_monthly >= 0),
    CONSTRAINT `fk_backup_schedules_instances` FOREIGN KEY (`instance_id`) REFERENCES `instances` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_backup_schedules_worlds` FOREIGN KEY (`instance_id`, `world_id`) REFERENCES `worlds` (`instance_id`, `id`) ON DELETE CASCADE
);

CREATE TABLE `jobs` (
    `id` int NOT NULL AUTO_INCREMENT,
    `instance_id` int NULL,
    `type` varchar(20) NOT NULL,
    `triggered_by` varchar(20) NOT NULL,
    `status` varchar(20) NOT NULL,
    `queued_utc` datetime(6) NOT NULL,
    `started_utc` datetime(6) NULL,
    `finished_utc` datetime(6) NULL,
    `error_message` varchar(2000) NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_jobs_finished_after_started` CHECK (finished_utc IS NULL OR (started_utc IS NOT NULL AND finished_utc >= started_utc)),
    CONSTRAINT `ck_jobs_status` CHECK (status IN ('Queued', 'Running', 'Succeeded', 'Failed', 'Cancelled')),
    CONSTRAINT `ck_jobs_triggered_by` CHECK (triggered_by IN ('Schedule', 'User', 'System')),
    CONSTRAINT `ck_jobs_type` CHECK (type IN ('Backup', 'Restore', 'Clone', 'Start', 'Stop', 'Scan')),
    CONSTRAINT `fk_jobs_instances` FOREIGN KEY (`instance_id`) REFERENCES `instances` (`id`) ON DELETE CASCADE
);

CREATE TABLE `secrets` (
    `name` varchar(100) NOT NULL,
    `value_encrypted` text NOT NULL,
    `updated_utc` datetime(6) NOT NULL,
    PRIMARY KEY (`name`)
);

CREATE TABLE `settings` (
    `name` varchar(100) NOT NULL,
    `value` varchar(2000) NOT NULL,
    `updated_utc` datetime(6) NOT NULL,
    PRIMARY KEY (`name`)
);

CREATE TABLE `backups` (
    `id` int NOT NULL AUTO_INCREMENT,
    `instance_id` int NULL,
    `world_id` int NULL,
    `job_id` int NULL,
    `instance_name` varchar(200) NOT NULL,
    `world_title` varchar(200) NULL,
    `foundry_version` varchar(20) NOT NULL,
    `notes` varchar(500) NULL,
    `file_name` varchar(255) NOT NULL,
    `size_bytes` bigint NOT NULL,
    `sha256` char(64) NOT NULL,
    `created_utc` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_backups_size` CHECK (size_bytes >= 0),
    CONSTRAINT `fk_backups_instances` FOREIGN KEY (`instance_id`) REFERENCES `instances` (`id`) ON DELETE SET NULL,
    CONSTRAINT `fk_backups_jobs` FOREIGN KEY (`job_id`) REFERENCES `jobs` (`id`) ON DELETE SET NULL,
    CONSTRAINT `fk_backups_worlds` FOREIGN KEY (`world_id`) REFERENCES `worlds` (`id`) ON DELETE SET NULL
);

CREATE TABLE `events` (
    `id` int NOT NULL AUTO_INCREMENT,
    `occurred_utc` datetime(6) NOT NULL,
    `severity` varchar(20) NOT NULL,
    `type` varchar(50) NOT NULL,
    `message` varchar(1000) NOT NULL,
    `instance_id` int NULL,
    `instance_name` varchar(200) NULL,
    `job_id` int NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_events_severity` CHECK (severity IN ('Info', 'Warning', 'Error')),
    CONSTRAINT `fk_events_instances` FOREIGN KEY (`instance_id`) REFERENCES `instances` (`id`) ON DELETE SET NULL,
    CONSTRAINT `fk_events_jobs` FOREIGN KEY (`job_id`) REFERENCES `jobs` (`id`) ON DELETE SET NULL
);

CREATE TABLE `backup_destinations` (
    `id` int NOT NULL AUTO_INCREMENT,
    `name` varchar(100) NOT NULL,
    `kind` varchar(20) NOT NULL,
    `location` varchar(500) NOT NULL,
    `credentials_secret` varchar(100) NULL,
    `is_enabled` tinyint(1) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_backup_destinations_kind` CHECK (kind IN ('Local', 'Rclone')),
    CONSTRAINT `fk_backup_destinations_secrets` FOREIGN KEY (`credentials_secret`) REFERENCES `secrets` (`name`) ON DELETE RESTRICT
);

CREATE TABLE `licences` (
    `id` int NOT NULL AUTO_INCREMENT,
    `label` varchar(100) NOT NULL,
    `key_secret` varchar(100) NOT NULL,
    `created_utc` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_licences_secrets` FOREIGN KEY (`key_secret`) REFERENCES `secrets` (`name`) ON DELETE RESTRICT
);

CREATE TABLE `notification_targets` (
    `id` int NOT NULL AUTO_INCREMENT,
    `name` varchar(100) NOT NULL,
    `kind` varchar(20) NOT NULL,
    `target_secret` varchar(100) NOT NULL,
    `min_severity` varchar(20) NOT NULL,
    `is_enabled` tinyint(1) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_notification_targets_kind` CHECK (kind IN ('Discord', 'Ntfy', 'Email')),
    CONSTRAINT `ck_notification_targets_min_severity` CHECK (min_severity IN ('Info', 'Warning', 'Error')),
    CONSTRAINT `fk_notification_targets_secrets` FOREIGN KEY (`target_secret`) REFERENCES `secrets` (`name`) ON DELETE RESTRICT
);

CREATE TABLE `backup_copies` (
    `backup_id` int NOT NULL,
    `destination_id` int NOT NULL,
    `path` varchar(1000) NOT NULL,
    `status` varchar(20) NOT NULL,
    `copied_utc` datetime(6) NULL,
    `verified_utc` datetime(6) NULL,
    PRIMARY KEY (`backup_id`, `destination_id`),
    CONSTRAINT `ck_backup_copies_copied` CHECK (status NOT IN ('Copied', 'Verified') OR copied_utc IS NOT NULL),
    CONSTRAINT `ck_backup_copies_status` CHECK (status IN ('Pending', 'Copied', 'Verified', 'Failed')),
    CONSTRAINT `ck_backup_copies_verified` CHECK (status <> 'Verified' OR verified_utc IS NOT NULL),
    CONSTRAINT `fk_backup_copies_backups` FOREIGN KEY (`backup_id`) REFERENCES `backups` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_backup_copies_destinations` FOREIGN KEY (`destination_id`) REFERENCES `backup_destinations` (`id`) ON DELETE RESTRICT
);

CREATE TABLE `backup_schedule_destinations` (
    `schedule_id` int NOT NULL,
    `destination_id` int NOT NULL,
    PRIMARY KEY (`schedule_id`, `destination_id`),
    CONSTRAINT `fk_backup_schedule_destinations_destinations` FOREIGN KEY (`destination_id`) REFERENCES `backup_destinations` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `fk_backup_schedule_destinations_schedules` FOREIGN KEY (`schedule_id`) REFERENCES `backup_schedules` (`id`) ON DELETE CASCADE
);

CREATE TABLE `event_deliveries` (
    `event_id` int NOT NULL,
    `target_id` int NOT NULL,
    `status` varchar(20) NOT NULL,
    `attempts` smallint NOT NULL,
    `sent_utc` datetime(6) NULL,
    `error_message` varchar(1000) NULL,
    PRIMARY KEY (`event_id`, `target_id`),
    CONSTRAINT `ck_event_deliveries_attempts` CHECK (attempts >= 0),
    CONSTRAINT `ck_event_deliveries_status` CHECK (status IN ('Pending', 'Sent', 'Failed')),
    CONSTRAINT `fk_event_deliveries_events` FOREIGN KEY (`event_id`) REFERENCES `events` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_event_deliveries_targets` FOREIGN KEY (`target_id`) REFERENCES `notification_targets` (`id`) ON DELETE CASCADE
);

CREATE INDEX `ix_instances_id_launch_world_id` ON `instances` (`id`, `launch_world_id`);

CREATE INDEX `ix_instances_licence_id` ON `instances` (`licence_id`);

CREATE UNIQUE INDEX `ux_instances_admin_key_secret` ON `instances` (`admin_key_secret`);

ALTER TABLE `instances` ADD CONSTRAINT `ck_instances_mode` CHECK (mode IN ('Dedicated', 'Rotating'));

CREATE INDEX `ix_backup_copies_destination_id` ON `backup_copies` (`destination_id`);

CREATE UNIQUE INDEX `ux_backup_destinations_credentials_secret` ON `backup_destinations` (`credentials_secret`);

CREATE UNIQUE INDEX `ux_backup_destinations_name` ON `backup_destinations` (`name`);

CREATE INDEX `ix_backup_schedule_destinations_destination_id` ON `backup_schedule_destinations` (`destination_id`);

CREATE INDEX `ix_backup_schedules_instance_id_world_id` ON `backup_schedules` (`instance_id`, `world_id`);

CREATE INDEX `ix_backups_created_utc` ON `backups` (`created_utc`);

CREATE INDEX `ix_backups_instance_id` ON `backups` (`instance_id`);

CREATE INDEX `ix_backups_job_id` ON `backups` (`job_id`);

CREATE INDEX `ix_backups_world_id` ON `backups` (`world_id`);

CREATE UNIQUE INDEX `ux_backups_file_name` ON `backups` (`file_name`);

CREATE INDEX `ix_event_deliveries_target_id` ON `event_deliveries` (`target_id`);

CREATE INDEX `ix_events_instance_id` ON `events` (`instance_id`);

CREATE INDEX `ix_events_job_id` ON `events` (`job_id`);

CREATE INDEX `ix_events_occurred_utc` ON `events` (`occurred_utc`);

CREATE INDEX `ix_jobs_instance_id` ON `jobs` (`instance_id`);

CREATE UNIQUE INDEX `ux_licences_key_secret` ON `licences` (`key_secret`);

CREATE UNIQUE INDEX `ux_licences_label` ON `licences` (`label`);

CREATE UNIQUE INDEX `ux_notification_targets_name` ON `notification_targets` (`name`);

CREATE UNIQUE INDEX `ux_notification_targets_target_secret` ON `notification_targets` (`target_secret`);

ALTER TABLE `instances` ADD CONSTRAINT `fk_instances_launch_world` FOREIGN KEY (`id`, `launch_world_id`) REFERENCES `worlds` (`instance_id`, `id`) ON DELETE RESTRICT;

ALTER TABLE `instances` ADD CONSTRAINT `fk_instances_licences` FOREIGN KEY (`licence_id`) REFERENCES `licences` (`id`) ON DELETE RESTRICT;

ALTER TABLE `instances` ADD CONSTRAINT `fk_instances_secrets` FOREIGN KEY (`admin_key_secret`) REFERENCES `secrets` (`name`) ON DELETE RESTRICT;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261210153307_DataModelV1', '10.0.15');

ALTER TABLE `instances` ADD `archived_utc` datetime(6) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261211142934_InstanceArchive', '10.0.15');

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

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261211162525_BackupOverviewView', '10.0.15');

COMMIT;

