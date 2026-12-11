namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// Queries on the <c>v_backup_overview</c> view (see the BackupOverviewView migration for its SQL).
/// A view is read-only, so there is no CRUD here.
/// </summary>
public static class BackupOverviewQueries
{
    // Report: backups per system. GROUP BY with aggregates: COUNT, SUM, AVG and MAX.
    // Deleted systems group under the name their backups were made under (instance_id is NULL).
    // No parameters.
    public static string BackupsPerSystem => """
        SELECT v.instance_id,
               v.instance_name,
               COUNT(*) AS backups,
               COUNT(CASE WHEN v.triggered_by = 'User' THEN 1 END) AS manual_backups,
               SUM(v.size_bytes) AS total_bytes,
               AVG(v.size_bytes) AS average_bytes,
               MAX(v.created_utc) AS last_backup_utc,
               SUM(v.pending_copies) AS pending_copies,
               SUM(v.failed_copies) AS failed_copies
        FROM v_backup_overview v
        GROUP BY v.instance_id, v.instance_name
        ORDER BY total_bytes DESC, v.instance_name;
        """;
}
