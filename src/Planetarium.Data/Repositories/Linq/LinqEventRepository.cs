using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>The event log with EF Core LINQ.</summary>
public sealed class LinqEventRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IEventRepository
{
    public async Task<PagedResult<EventEntry>> GetLatestAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = await db.Events.CountAsync(ct);
        var items = await (
                from e in db.Events
                join i in db.Instances on e.InstanceId equals i.Id into systems
                from i in systems.DefaultIfEmpty()
                orderby e.OccurredUtc descending, e.Id descending
                select new EventEntry(e.Id, e.OccurredUtc, e.Severity, e.Type, e.Message, e.InstanceId,
                    i != null ? i.Name : e.InstanceName))
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .ToListAsync(ct);

        items = items.Select(x => x with { OccurredUtc = DateTime.SpecifyKind(x.OccurredUtc, DateTimeKind.Utc) }).ToList();
        return new PagedResult<EventEntry>(items, total, page, pageSize);
    }
}
