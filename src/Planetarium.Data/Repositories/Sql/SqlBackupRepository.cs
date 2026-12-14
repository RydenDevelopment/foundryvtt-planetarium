using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>The Backups page with hand-written SQL (<see cref="BackupQueries"/>).</summary>
public sealed class SqlBackupRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IBackupRepository
{
    public async Task<PagedResult<BackupOverview>> GetHistoryAsync(string? systemName, int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(BackupQueries.HistoryCount, [db.Param("@System", systemName)], ct));
        var items = await db.ReadAsync(BackupQueries.History,
            [db.Param("@System", systemName), .. PageParams(db, page, pageSize)],
            r => new BackupOverview
            {
                BackupId = Convert.ToInt32(r["backup_id"]),
                CreatedUtc = Utc(r["created_utc"]),
                InstanceId = NullableInt(r, "instance_id"),
                InstanceName = (string)r["instance_name"],
                WorldId = NullableInt(r, "world_id"),
                WorldTitle = r.GetNullableString("world_title"),
                FoundryVersion = (string)r["foundry_version"],
                Notes = r.GetNullableString("notes"),
                FileName = (string)r["file_name"],
                SizeBytes = Convert.ToInt64(r["size_bytes"]),
                JobStatus = r.GetNullableString("job_status") is { } status ? Enum.Parse<JobStatus>(status) : null,
                TriggeredBy = r.GetNullableString("triggered_by") is { } trigger ? Enum.Parse<JobTrigger>(trigger) : null,
                Copies = Convert.ToInt64(r["copies"]),
                VerifiedCopies = Convert.ToInt64(r["verified_copies"]),
                CopiedCopies = Convert.ToInt64(r["copied_copies"]),
                PendingCopies = Convert.ToInt64(r["pending_copies"]),
                FailedCopies = Convert.ToInt64(r["failed_copies"]),
            }, ct);
        return new PagedResult<BackupOverview>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<string>> GetHistorySystemsAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.ReadAsync(BackupQueries.HistorySystems, [], r => (string)r["instance_name"], ct);
    }

    public async Task<PagedResult<ScheduleSummary>> GetSchedulesAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(BackupQueries.ScheduleCount, [], ct));
        var destinations = await db.ReadAsync(BackupQueries.ScheduleDestinations, PageParams(db, page, pageSize),
            r => (ScheduleId: Convert.ToInt32(r["schedule_id"]), Name: (string)r["name"]), ct);
        var items = await db.ReadAsync(BackupQueries.Schedules, PageParams(db, page, pageSize), r =>
        {
            var id = Convert.ToInt32(r["id"]);
            return new ScheduleSummary(
                id,
                Convert.ToInt32(r["instance_id"]),
                (string)r["instance_name"],
                !r.IsDBNull(r.GetOrdinal("archived_utc")),
                r.GetNullableString("world_title"),
                (string)r["cron"],
                Convert.ToInt32(r["keep_daily"]),
                Convert.ToInt32(r["keep_weekly"]),
                Convert.ToInt32(r["keep_monthly"]),
                Convert.ToBoolean(r["is_enabled"]),
                r.IsDBNull(r.GetOrdinal("last_run_utc")) ? null : Utc(r["last_run_utc"]),
                destinations.Where(d => d.ScheduleId == id).Select(d => d.Name).ToList());
        }, ct);
        return new PagedResult<ScheduleSummary>(items, total, page, pageSize);
    }

    public async Task<PagedResult<DestinationSummary>> GetDestinationsAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(BackupQueries.DestinationCount, [], ct));
        var items = await db.ReadAsync(BackupQueries.Destinations, PageParams(db, page, pageSize), r => new DestinationSummary(
            Convert.ToInt32(r["id"]),
            (string)r["name"],
            Enum.Parse<DestinationKind>((string)r["kind"]),
            (string)r["location"],
            r.GetNullableString("credentials_secret"),
            Convert.ToBoolean(r["is_enabled"]),
            Convert.ToInt32(r["copies"]),
            Convert.ToInt32(r["failed_copies"]),
            Convert.ToInt64(r["stored_bytes"]),
            Convert.ToInt32(r["schedules"])), ct);
        return new PagedResult<DestinationSummary>(items, total, page, pageSize);
    }

    private static DbParameter[] PageParams(DbContext db, int page, int pageSize) =>
        [db.Param("@Skip", Paging.Skip(page, pageSize)), db.Param("@Take", pageSize)];

    private static int? NullableInt(DbDataReader r, string column) =>
        r.IsDBNull(r.GetOrdinal(column)) ? null : Convert.ToInt32(r[column]);

    private static DateTime Utc(object value) => DateTime.SpecifyKind(Convert.ToDateTime(value), DateTimeKind.Utc);
}
