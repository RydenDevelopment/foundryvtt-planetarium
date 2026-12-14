using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>The reports with EF Core LINQ; the same results as the hand-written SQL.</summary>
public sealed class LinqReportRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IReportRepository
{
    public async Task<IReadOnlyList<BackupsPerSystem>> BackupsPerSystemAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var rows = await db.BackupOverviews
            .GroupBy(v => new { v.InstanceId, v.InstanceName })
            .Select(g => new
            {
                g.Key.InstanceId,
                g.Key.InstanceName,
                Backups = g.Count(),
                Manual = g.Count(v => v.TriggeredBy == JobTrigger.User),
                Total = g.Sum(v => v.SizeBytes),
                Average = g.Average(v => (double)v.SizeBytes),
                Last = g.Max(v => v.CreatedUtc),
                Pending = g.Sum(v => v.PendingCopies),
                Failed = g.Sum(v => v.FailedCopies),
            })
            .ToListAsync(ct);

        return rows
            .Select(x => new BackupsPerSystem(x.InstanceId, x.InstanceName, x.Backups, x.Manual, x.Total,
                (long)Math.Round(x.Average, MidpointRounding.ToEven), DateTime.SpecifyKind(x.Last, DateTimeKind.Utc),
                (int)x.Pending, (int)x.Failed))
            .OrderByDescending(x => x.TotalBytes).ThenBy(x => x.SystemName, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<IReadOnlyList<EventsPerSystem>> EventsPerSystemAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var rows = await (
                from e in db.Events
                join i in db.Instances on e.InstanceId equals i.Id into systems
                from i in systems.DefaultIfEmpty()
                select new
                {
                    e.InstanceId,
                    Name = i != null ? i.Name : e.InstanceName,
                    e.Severity,
                    e.OccurredUtc,
                    Failed = db.EventDeliveries.Count(d => d.EventId == e.Id && d.Status == DeliveryStatus.Failed),
                })
            .GroupBy(x => new { x.InstanceId, x.Name })
            .Select(g => new
            {
                g.Key.InstanceId,
                g.Key.Name,
                Events = g.Count(),
                Info = g.Count(x => x.Severity == EventSeverity.Info),
                Warnings = g.Count(x => x.Severity == EventSeverity.Warning),
                Errors = g.Count(x => x.Severity == EventSeverity.Error),
                Last = g.Max(x => x.OccurredUtc),
                Failed = g.Sum(x => x.Failed),
            })
            .ToListAsync(ct);

        return rows
            .Select(x => new EventsPerSystem(x.InstanceId, x.Name, x.Events, x.Info, x.Warnings, x.Errors,
                DateTime.SpecifyKind(x.Last, DateTimeKind.Utc), x.Failed))
            .OrderByDescending(x => x.Errors).ThenByDescending(x => x.Warnings)
            .ThenBy(x => x.SystemName, StringComparer.Ordinal)
            .ToList();
    }
}
