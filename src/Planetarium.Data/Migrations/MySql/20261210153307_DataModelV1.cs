using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Planetarium.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class DataModelV1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-edited: EF wanted to drop auto-increment from instances.id, because id is also part
            // of the composite launch-world foreign key. That AlterColumn is removed in Up and Down, so
            // id keeps the auto-increment it got in InitialCreate.
            migrationBuilder.DropColumn(
                name: "game_system",
                table: "worlds");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "worlds");

            // Hand-edited: EF guessed a rename, but archived_utc is a new fact. Renaming would mark every
            // world that was ever played as archived.
            migrationBuilder.DropColumn(
                name: "last_played_utc",
                table: "worlds");

            migrationBuilder.AddColumn<DateTime>(
                name: "archived_utc",
                table: "worlds",
                type: "datetime(6)",
                nullable: true);

            // Hand-edited: instances without a version get an empty one, so the column can become
            // NOT NULL. No DEFAULT is left behind: new rows must give a version.
            migrationBuilder.Sql("UPDATE instances SET foundry_version = '' WHERE foundry_version IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "foundry_version",
                table: "instances",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20,
                oldNullable: true);


            migrationBuilder.AddColumn<string>(
                name: "admin_key_secret",
                table: "instances",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "launch_world_id",
                table: "instances",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "licence_id",
                table: "instances",
                type: "int",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ux_worlds_instance_id",
                table: "worlds",
                columns: new[] { "instance_id", "id" });

            migrationBuilder.CreateTable(
                name: "backup_schedules",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    instance_id = table.Column<int>(type: "int", nullable: false),
                    world_id = table.Column<int>(type: "int", nullable: true),
                    cron = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    keep_daily = table.Column<short>(type: "smallint", nullable: false),
                    keep_weekly = table.Column<short>(type: "smallint", nullable: false),
                    keep_monthly = table.Column<short>(type: "smallint", nullable: false),
                    is_enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    last_run_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backup_schedules", x => x.id);
                    table.CheckConstraint("ck_backup_schedules_keep", "keep_daily >= 0 AND keep_weekly >= 0 AND keep_monthly >= 0");
                    table.ForeignKey(
                        name: "fk_backup_schedules_instances",
                        column: x => x.instance_id,
                        principalTable: "instances",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_backup_schedules_worlds",
                        columns: x => new { x.instance_id, x.world_id },
                        principalTable: "worlds",
                        principalColumns: new[] { "instance_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "jobs",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    instance_id = table.Column<int>(type: "int", nullable: true),
                    type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    triggered_by = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    queued_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    started_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    finished_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    error_message = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_jobs", x => x.id);
                    table.CheckConstraint("ck_jobs_finished_after_started", "finished_utc IS NULL OR (started_utc IS NOT NULL AND finished_utc >= started_utc)");
                    table.CheckConstraint("ck_jobs_status", "status IN ('Queued', 'Running', 'Succeeded', 'Failed', 'Cancelled')");
                    table.CheckConstraint("ck_jobs_triggered_by", "triggered_by IN ('Schedule', 'User', 'System')");
                    table.CheckConstraint("ck_jobs_type", "type IN ('Backup', 'Restore', 'Clone', 'Start', 'Stop', 'Scan')");
                    table.ForeignKey(
                        name: "fk_jobs_instances",
                        column: x => x.instance_id,
                        principalTable: "instances",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "secrets",
                columns: table => new
                {
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    value_encrypted = table.Column<string>(type: "text", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_secrets", x => x.name);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    value = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    updated_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings", x => x.name);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "backups",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    instance_id = table.Column<int>(type: "int", nullable: true),
                    world_id = table.Column<int>(type: "int", nullable: true),
                    job_id = table.Column<int>(type: "int", nullable: true),
                    instance_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    world_title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    foundry_version = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    file_name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "char(64)", fixedLength: true, maxLength: 64, nullable: false),
                    created_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backups", x => x.id);
                    table.CheckConstraint("ck_backups_size", "size_bytes >= 0");
                    table.ForeignKey(
                        name: "fk_backups_instances",
                        column: x => x.instance_id,
                        principalTable: "instances",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_backups_jobs",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_backups_worlds",
                        column: x => x.world_id,
                        principalTable: "worlds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "events",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    occurred_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    severity = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    type = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    message = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
                    instance_id = table.Column<int>(type: "int", nullable: true),
                    instance_name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    job_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_events", x => x.id);
                    table.CheckConstraint("ck_events_severity", "severity IN ('Info', 'Warning', 'Error')");
                    table.ForeignKey(
                        name: "fk_events_instances",
                        column: x => x.instance_id,
                        principalTable: "instances",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_events_jobs",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "backup_destinations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    location = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    credentials_secret = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    is_enabled = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backup_destinations", x => x.id);
                    table.CheckConstraint("ck_backup_destinations_kind", "kind IN ('Local', 'Rclone')");
                    table.ForeignKey(
                        name: "fk_backup_destinations_secrets",
                        column: x => x.credentials_secret,
                        principalTable: "secrets",
                        principalColumn: "name",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "licences",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    label = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    key_secret = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    created_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_licences", x => x.id);
                    table.ForeignKey(
                        name: "fk_licences_secrets",
                        column: x => x.key_secret,
                        principalTable: "secrets",
                        principalColumn: "name",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "notification_targets",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    target_secret = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    min_severity = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    is_enabled = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_targets", x => x.id);
                    table.CheckConstraint("ck_notification_targets_kind", "kind IN ('Discord', 'Ntfy', 'Email')");
                    table.CheckConstraint("ck_notification_targets_min_severity", "min_severity IN ('Info', 'Warning', 'Error')");
                    table.ForeignKey(
                        name: "fk_notification_targets_secrets",
                        column: x => x.target_secret,
                        principalTable: "secrets",
                        principalColumn: "name",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "backup_copies",
                columns: table => new
                {
                    backup_id = table.Column<int>(type: "int", nullable: false),
                    destination_id = table.Column<int>(type: "int", nullable: false),
                    path = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    copied_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    verified_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backup_copies", x => new { x.backup_id, x.destination_id });
                    table.CheckConstraint("ck_backup_copies_copied", "status NOT IN ('Copied', 'Verified') OR copied_utc IS NOT NULL");
                    table.CheckConstraint("ck_backup_copies_status", "status IN ('Pending', 'Copied', 'Verified', 'Failed')");
                    table.CheckConstraint("ck_backup_copies_verified", "status <> 'Verified' OR verified_utc IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_backup_copies_backups",
                        column: x => x.backup_id,
                        principalTable: "backups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_backup_copies_destinations",
                        column: x => x.destination_id,
                        principalTable: "backup_destinations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "backup_schedule_destinations",
                columns: table => new
                {
                    schedule_id = table.Column<int>(type: "int", nullable: false),
                    destination_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backup_schedule_destinations", x => new { x.schedule_id, x.destination_id });
                    table.ForeignKey(
                        name: "fk_backup_schedule_destinations_destinations",
                        column: x => x.destination_id,
                        principalTable: "backup_destinations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_backup_schedule_destinations_schedules",
                        column: x => x.schedule_id,
                        principalTable: "backup_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "event_deliveries",
                columns: table => new
                {
                    event_id = table.Column<int>(type: "int", nullable: false),
                    target_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    attempts = table.Column<short>(type: "smallint", nullable: false),
                    sent_utc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    error_message = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_deliveries", x => new { x.event_id, x.target_id });
                    table.CheckConstraint("ck_event_deliveries_attempts", "attempts >= 0");
                    table.CheckConstraint("ck_event_deliveries_status", "status IN ('Pending', 'Sent', 'Failed')");
                    table.ForeignKey(
                        name: "fk_event_deliveries_events",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_event_deliveries_targets",
                        column: x => x.target_id,
                        principalTable: "notification_targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "ix_instances_id_launch_world_id",
                table: "instances",
                columns: new[] { "id", "launch_world_id" });

            migrationBuilder.CreateIndex(
                name: "ix_instances_licence_id",
                table: "instances",
                column: "licence_id");

            migrationBuilder.CreateIndex(
                name: "ux_instances_admin_key_secret",
                table: "instances",
                column: "admin_key_secret",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_instances_mode",
                table: "instances",
                sql: "mode IN ('Dedicated', 'Rotating')");

            migrationBuilder.CreateIndex(
                name: "ix_backup_copies_destination_id",
                table: "backup_copies",
                column: "destination_id");

            migrationBuilder.CreateIndex(
                name: "ux_backup_destinations_credentials_secret",
                table: "backup_destinations",
                column: "credentials_secret",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_backup_destinations_name",
                table: "backup_destinations",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_backup_schedule_destinations_destination_id",
                table: "backup_schedule_destinations",
                column: "destination_id");

            migrationBuilder.CreateIndex(
                name: "ix_backup_schedules_instance_id_world_id",
                table: "backup_schedules",
                columns: new[] { "instance_id", "world_id" });

            migrationBuilder.CreateIndex(
                name: "ix_backups_created_utc",
                table: "backups",
                column: "created_utc");

            migrationBuilder.CreateIndex(
                name: "ix_backups_instance_id",
                table: "backups",
                column: "instance_id");

            migrationBuilder.CreateIndex(
                name: "ix_backups_job_id",
                table: "backups",
                column: "job_id");

            migrationBuilder.CreateIndex(
                name: "ix_backups_world_id",
                table: "backups",
                column: "world_id");

            migrationBuilder.CreateIndex(
                name: "ux_backups_file_name",
                table: "backups",
                column: "file_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_event_deliveries_target_id",
                table: "event_deliveries",
                column: "target_id");

            migrationBuilder.CreateIndex(
                name: "ix_events_instance_id",
                table: "events",
                column: "instance_id");

            migrationBuilder.CreateIndex(
                name: "ix_events_job_id",
                table: "events",
                column: "job_id");

            migrationBuilder.CreateIndex(
                name: "ix_events_occurred_utc",
                table: "events",
                column: "occurred_utc");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_instance_id",
                table: "jobs",
                column: "instance_id");

            migrationBuilder.CreateIndex(
                name: "ux_licences_key_secret",
                table: "licences",
                column: "key_secret",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_licences_label",
                table: "licences",
                column: "label",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_notification_targets_name",
                table: "notification_targets",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_notification_targets_target_secret",
                table: "notification_targets",
                column: "target_secret",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_instances_launch_world",
                table: "instances",
                columns: new[] { "id", "launch_world_id" },
                principalTable: "worlds",
                principalColumns: new[] { "instance_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_instances_licences",
                table: "instances",
                column: "licence_id",
                principalTable: "licences",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_instances_secrets",
                table: "instances",
                column: "admin_key_secret",
                principalTable: "secrets",
                principalColumn: "name",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_instances_launch_world",
                table: "instances");

            migrationBuilder.DropForeignKey(
                name: "fk_instances_licences",
                table: "instances");

            migrationBuilder.DropForeignKey(
                name: "fk_instances_secrets",
                table: "instances");

            migrationBuilder.DropTable(
                name: "backup_copies");

            migrationBuilder.DropTable(
                name: "backup_schedule_destinations");

            migrationBuilder.DropTable(
                name: "event_deliveries");

            migrationBuilder.DropTable(
                name: "licences");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "backups");

            migrationBuilder.DropTable(
                name: "backup_destinations");

            migrationBuilder.DropTable(
                name: "backup_schedules");

            migrationBuilder.DropTable(
                name: "events");

            migrationBuilder.DropTable(
                name: "notification_targets");

            migrationBuilder.DropTable(
                name: "jobs");

            migrationBuilder.DropTable(
                name: "secrets");

            migrationBuilder.DropUniqueConstraint(
                name: "ux_worlds_instance_id",
                table: "worlds");

            migrationBuilder.DropIndex(
                name: "ix_instances_id_launch_world_id",
                table: "instances");

            migrationBuilder.DropIndex(
                name: "ix_instances_licence_id",
                table: "instances");

            migrationBuilder.DropIndex(
                name: "ux_instances_admin_key_secret",
                table: "instances");

            migrationBuilder.DropCheckConstraint(
                name: "ck_instances_mode",
                table: "instances");

            migrationBuilder.DropColumn(
                name: "admin_key_secret",
                table: "instances");

            migrationBuilder.DropColumn(
                name: "launch_world_id",
                table: "instances");

            migrationBuilder.DropColumn(
                name: "licence_id",
                table: "instances");

            migrationBuilder.DropColumn(
                name: "archived_utc",
                table: "worlds");

            migrationBuilder.AddColumn<DateTime>(
                name: "last_played_utc",
                table: "worlds",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "game_system",
                table: "worlds",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "worlds",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "foundry_version",
                table: "instances",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20);

        }
    }
}
