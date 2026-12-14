namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>Queries on the <c>events</c> table.</summary>
public static class EventQueries
{
    // The event log: one page of events, newest first, with the system's current name (or the name
    // saved with the event if the system was deleted).
    // SET @Skip = 0;
    // SET @Take = 25;
    public static string Latest => """
        SELECT e.id, e.occurred_utc, e.severity, e.type, e.message, e.instance_id,
               COALESCE(i.name, e.instance_name) AS instance_name
        FROM events e
        LEFT JOIN instances i ON i.id = e.instance_id
        ORDER BY e.occurred_utc DESC, e.id DESC
        LIMIT @Take OFFSET @Skip;
        """;

    // The number of events, for the pager.
    // No parameters.
    public static string Count => """
        SELECT COUNT(*) FROM events;
        """;

    // Report: events per system by severity. GROUP BY with COUNT and MAX.
    // The derived table d counts each event's failed alerts first, so joining it doesn't
    // repeat the event rows (an event can have several deliveries).
    // Events about Planetarium itself have no system and group as one row with a NULL name.
    // No parameters.
    public static string EventsPerSystem => """
        SELECT e.instance_id,
               COALESCE(i.name, e.instance_name) AS instance_name,
               COUNT(*) AS events,
               COUNT(CASE WHEN e.severity = 'Info' THEN 1 END) AS info,
               COUNT(CASE WHEN e.severity = 'Warning' THEN 1 END) AS warnings,
               COUNT(CASE WHEN e.severity = 'Error' THEN 1 END) AS errors,
               MAX(e.occurred_utc) AS last_event_utc,
               COALESCE(SUM(d.failed), 0) AS failed_alerts
        FROM events e
        LEFT JOIN instances i ON i.id = e.instance_id
        LEFT JOIN (SELECT event_id, COUNT(*) AS failed
                   FROM event_deliveries
                   WHERE status = 'Failed'
                   GROUP BY event_id) d ON d.event_id = e.id
        GROUP BY e.instance_id, COALESCE(i.name, e.instance_name)
        ORDER BY errors DESC, warnings DESC, instance_name;
        """;
}
