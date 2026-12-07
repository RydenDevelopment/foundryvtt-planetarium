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

COMMIT;

