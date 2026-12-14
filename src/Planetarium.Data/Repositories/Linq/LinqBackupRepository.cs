using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>The Backups page with EF Core LINQ; the same results as the hand-written SQL.</summary>
public sealed class LinqBackupRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IBackupRepository
{
    public async Task<PagedResult<BackupOverview>> GetHistoryAsync(string? systemName, int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var query = db.BackupOverviews.AsNoTracking();
        if (systemName is not null)
        {
            query = query.Where(v => v.InstanceName == systemName);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(v => v.CreatedUtc).ThenByDescending(v => v.BackupId)
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .ToListAsync(ct);
        foreach (var item in items)
        {
            item.CreatedUtc = DateTime.SpecifyKind(item.CreatedUtc, DateTimeKind.Utc);
        }

        return new PagedResult<BackupOverview>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<string>> GetHistorySystemsAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.BackupOverviews
            .Select(v => v.InstanceName).Distinct()
            .OrderBy(name => name)
            .Take(Paging.MaxPageSize)
            .ToListAsync(ct);
    }

    public async Task<PagedResult<ScheduleSummary>> GetSchedulesAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = await db.BackupSchedules.CountAsync(ct);
        var rows = await (
                from s in db.BackupSchedules
                join i in db.Instances on s.InstanceId equals i.Id
                join w in db.Worlds on s.WorldId equals w.Id into ws
                from w in ws.DefaultIfEmpty()
                orderby i.Name, s.Id
                select new
                {
                    Schedule = s,
                    SystemName = i.Name,
                    SystemArchived = i.ArchivedUtc != null,
                    WorldTitle = w != null ? w.Title : null,
                })
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .AsNoTracking()
            .ToListAsync(ct);

        var ids = rows.Select(r => r.Schedule.Id).ToList();
        var destinations = await (
                from sd in db.BackupScheduleDestinations
                join d in db.BackupDestinations on sd.DestinationId equals d.Id
                where ids.Contains(sd.ScheduleId)
                orderby sd.ScheduleId, d.Name
                select new { sd.ScheduleId, d.Name })
            .ToListAsync(ct);

        var items = rows.Select(r => new ScheduleSummary(
                r.Schedule.Id, r.Schedule.InstanceId, r.SystemName, r.SystemArchived, r.WorldTitle, r.Schedule.Cron,
                r.Schedule.KeepDaily, r.Schedule.KeepWeekly, r.Schedule.KeepMonthly, r.Schedule.IsEnabled,
                r.Schedule.LastRunUtc is { } last ? DateTime.SpecifyKind(last, DateTimeKind.Utc) : null,
                destinations.Where(d => d.ScheduleId == r.Schedule.Id).Select(d => d.Name).ToList()))
            .ToList();
        return new PagedResult<ScheduleSummary>(items, total, page, pageSize);
    }

    public async Task<PagedResult<DestinationSummary>> GetDestinationsAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = await db.BackupDestinations.CountAsync(ct);
        var items = await db.BackupDestinations
            .OrderBy(d => d.Name).ThenBy(d => d.Id)
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .Select(d => new DestinationSummary(
                d.Id, d.Name, d.Kind, d.Location, d.CredentialsSecret, d.IsEnabled,
                db.BackupCopies.Count(c => c.DestinationId == d.Id),
                db.BackupCopies.Count(c => c.DestinationId == d.Id && c.Status == CopyStatus.Failed),
                (from c in db.BackupCopies
                 join b in db.Backups on c.BackupId equals b.Id
                 where c.DestinationId == d.Id && (c.Status == CopyStatus.Copied || c.Status == CopyStatus.Verified)
                 select (long?)b.SizeBytes).Sum() ?? 0,
                db.BackupScheduleDestinations.Count(sd => sd.DestinationId == d.Id)))
            .ToListAsync(ct);
        return new PagedResult<DestinationSummary>(items, total, page, pageSize);
    }
}
