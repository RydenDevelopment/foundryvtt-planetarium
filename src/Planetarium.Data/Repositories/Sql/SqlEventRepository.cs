using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>The event log with hand-written SQL (<see cref="EventQueries"/>).</summary>
public sealed class SqlEventRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IEventRepository
{
    public async Task<PagedResult<EventEntry>> GetLatestAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(EventQueries.Count, [], ct));
        var items = await db.ReadAsync(EventQueries.Latest,
            [db.Param("@Skip", Paging.Skip(page, pageSize)), db.Param("@Take", pageSize)],
            r => new EventEntry(
                Convert.ToInt32(r["id"]),
                DateTime.SpecifyKind(Convert.ToDateTime(r["occurred_utc"]), DateTimeKind.Utc),
                Enum.Parse<EventSeverity>((string)r["severity"]),
                (string)r["type"],
                (string)r["message"],
                r.IsDBNull(r.GetOrdinal("instance_id")) ? null : Convert.ToInt32(r["instance_id"]),
                r.GetNullableString("instance_name")),
            ct);
        return new PagedResult<EventEntry>(items, total, page, pageSize);
    }
}
