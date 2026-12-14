using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planetarium.Data.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class BackupOverviewView : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-written: EF never creates views. The same SQL runs on MySQL and SQLite.
            // One row per backup: the system's current name (or the name the backup was made under if the
            // system was deleted), the world, the job, and how many copies are in each state.
            // LEFT JOIN keeps backups whose system, world, job or copies are gone; COUNT(CASE ...) counts
            // only the matching copies (COUNT skips NULL).
            migrationBuilder.Sql("""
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW v_backup_overview;");
        }
    }
}
