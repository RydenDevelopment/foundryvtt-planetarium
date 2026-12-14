namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// Read-only queries for the Backups page: the backup history (from the <c>v_backup_overview</c> view),
/// schedules and destinations.
/// </summary>
public static class BackupQueries
{
    // The backup history, newest first, from the view. @System filters on the name shown in the history
    // (the system's current name, or the name a deleted system's backups were made under); NULL = all.
    // backup_id DESC keeps the order stable when two backups have the same time.
    // SET @System = NULL;
    // SET @Skip = 0;
    // SET @Take = 25;
    public static string History => """
        SELECT backup_id, created_utc, instance_id, instance_name, world_id, world_title, foundry_version,
               notes, file_name, size_bytes, job_status, triggered_by,
               copies, verified_copies, copied_copies, pending_copies, failed_copies
        FROM v_backup_overview
        WHERE @System IS NULL OR instance_name = @System
        ORDER BY created_utc DESC, backup_id DESC
        LIMIT @Take OFFSET @Skip;
        """;

    // How many backups match, for the pager.
    // SET @System = NULL;
    public static string HistoryCount => """
        SELECT COUNT(*)
        FROM v_backup_overview
        WHERE @System IS NULL OR instance_name = @System;
        """;

    // The system names in the history, for the filter. DISTINCT gives each name once.
    // No parameters.
    public static string HistorySystems => """
        SELECT DISTINCT instance_name
        FROM v_backup_overview
        ORDER BY instance_name
        LIMIT 200;
        """;

    // The schedules, by system name. JOIN instances: every schedule has a system (instance_id is
    // NOT NULL, and the schedule is deleted with it). LEFT JOIN worlds: world_id is NULL for a
    // whole-system schedule.
    // SET @Skip = 0;
    // SET @Take = 25;
    public static string Schedules => """
        SELECT s.id, s.instance_id, i.name AS instance_name, i.archived_utc, w.title AS world_title,
               s.cron, s.keep_daily, s.keep_weekly, s.keep_monthly, s.is_enabled, s.last_run_utc
        FROM backup_schedules s
        JOIN instances i ON i.id = s.instance_id
        LEFT JOIN worlds w ON w.id = s.world_id
        ORDER BY i.name, s.id
        LIMIT @Take OFFSET @Skip;
        """;

    // No parameters.
    public static string ScheduleCount => """
        SELECT COUNT(*)
        FROM backup_schedules;
        """;

    // The destinations of the schedules on the same page (M:N through backup_schedule_destinations).
    // The derived table p picks that page of schedules again, with the same ORDER BY, LIMIT and OFFSET.
    // SET @Skip = 0;
    // SET @Take = 25;
    public static string ScheduleDestinations => """
        SELECT sd.schedule_id, d.name
        FROM backup_schedule_destinations sd
        JOIN backup_destinations d ON d.id = sd.destination_id
        JOIN (SELECT s.id
              FROM backup_schedules s
              JOIN instances i ON i.id = s.instance_id
              ORDER BY i.name, s.id
              LIMIT @Take OFFSET @Skip) p ON p.id = sd.schedule_id
        ORDER BY sd.schedule_id, d.name;
        """;

    // The destinations, by name, with what each stores. GROUP BY counts the copies on it; only copies
    // that arrived (Copied or Verified) add to the stored size. The number of schedules comes from a
    // derived table that counts them per destination first: joining backup_schedule_destinations
    // directly would repeat every copy row once per schedule and multiply the counts.
    // SET @Skip = 0;
    // SET @Take = 25;
    public static string Destinations => """
        SELECT d.id, d.name, d.kind, d.location, d.credentials_secret, d.is_enabled,
               COUNT(c.backup_id) AS copies,
               COUNT(CASE WHEN c.status = 'Failed' THEN 1 END) AS failed_copies,
               COALESCE(SUM(CASE WHEN c.status IN ('Copied', 'Verified') THEN b.size_bytes END), 0) AS stored_bytes,
               COALESCE(sd.schedules, 0) AS schedules
        FROM backup_destinations d
        LEFT JOIN backup_copies c ON c.destination_id = d.id
        LEFT JOIN backups b ON b.id = c.backup_id
        LEFT JOIN (SELECT destination_id, COUNT(*) AS schedules
                   FROM backup_schedule_destinations
                   GROUP BY destination_id) sd ON sd.destination_id = d.id
        GROUP BY d.id, d.name, d.kind, d.location, d.credentials_secret, d.is_enabled, sd.schedules
        ORDER BY d.name, d.id
        LIMIT @Take OFFSET @Skip;
        """;

    // No parameters.
    public static string DestinationCount => """
        SELECT COUNT(*)
        FROM backup_destinations;
        """;
}
