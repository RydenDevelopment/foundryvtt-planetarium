using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>The reports with hand-written SQL (<see cref="BackupOverviewQueries"/>, <see cref="EventQueries"/>).</summary>
public sealed class SqlReportRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IReportRepository
{
    public async Task<IReadOnlyList<BackupsPerSystem>> BackupsPerSystemAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.ReadAsync(BackupOverviewQueries.BackupsPerSystem, [], r => new BackupsPerSystem(
            NullableInt(r, "instance_id"),
            (string)r["instance_name"],
            Convert.ToInt32(r["backups"]),
            Convert.ToInt32(r["manual_backups"]),
            Convert.ToInt64(r["total_bytes"]),
            Convert.ToInt64(Math.Round(Convert.ToDecimal(r["average_bytes"]))),
            Utc(r["last_backup_utc"]),
            Convert.ToInt32(r["pending_copies"]),
            Convert.ToInt32(r["failed_copies"])), ct);
    }

    public async Task<IReadOnlyList<EventsPerSystem>> EventsPerSystemAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.ReadAsync(EventQueries.EventsPerSystem, [], r => new EventsPerSystem(
            NullableInt(r, "instance_id"),
            r.GetNullableString("instance_name"),
            Convert.ToInt32(r["events"]),
            Convert.ToInt32(r["info"]),
            Convert.ToInt32(r["warnings"]),
            Convert.ToInt32(r["errors"]),
            Utc(r["last_event_utc"]),
            Convert.ToInt32(r["failed_alerts"])), ct);
    }

    private static int? NullableInt(DbDataReader r, string column) =>
        r.IsDBNull(r.GetOrdinal(column)) ? null : Convert.ToInt32(r[column]);

    // MAX() of a date gives a DateTime on MySQL and text on SQLite; both convert.
    private static DateTime Utc(object value) => DateTime.SpecifyKind(Convert.ToDateTime(value), DateTimeKind.Utc);
}
