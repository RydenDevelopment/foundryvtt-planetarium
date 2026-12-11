using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>
/// Instances with the hand-written SQL in <see cref="InstanceQueries"/>. The shared CRUD comes from
/// <see cref="SqlRepository{TEntity, TKey, TQueries}"/>; this class adds the lookup by service name,
/// the search and the delete transaction.
/// </summary>
public sealed class SqlInstanceRepository(IDbContextFactory<PlanetariumDbContext> contextFactory, ISqlDialect dialect)
    : SqlRepository<Instance, int, InstanceQueries>(contextFactory, dialect), IInstanceRepository
{
    public async Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        var rows = await QueryAsync(db, InstanceQueries.GetByServiceName,
            new Dictionary<string, object?> { ["ServiceName"] = serviceName }, ct);
        return rows.SingleOrDefault();
    }

    public async Task<PagedResult<InstanceOverview>> SearchAsync(InstanceSearch search, CancellationToken ct = default)
    {
        var (page, pageSize) = Paging.Normalize(search.Page, search.PageSize);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        var values = new Dictionary<string, object?>
        {
            ["Pattern"] = search.LikePattern,
            ["Archived"] = search.Archived ? 1 : 0,
            ["Sort"] = search.Sort.ToString(),
            ["Descending"] = search.Descending ? 1 : 0,
            ["Skip"] = Paging.Skip(page, pageSize),
            ["Take"] = pageSize,
        };

        var total = Convert.ToInt32(await db.ScalarAsync(
            InstanceQueries.SearchCount, Parameters(db, InstanceQueries.SearchCount, values: values), ct));
        var items = await db.ReadAsync(InstanceQueries.Search, Parameters(db, InstanceQueries.Search, values: values),
            r => new InstanceOverview(
                Convert.ToInt32(r["id"]),
                (string)r["name"],
                (string)r["service_name"],
                r.GetNullableString("hostname"),
                (string)r["foundry_version"],
                r.GetNullableString("licence_label"),
                r.GetNullableString("launch_world_title"),
                Convert.ToInt32(r["world_count"]),
                DateTime.SpecifyKind(Convert.ToDateTime(r["created_utc"]), DateTimeKind.Utc),
                r.IsDBNull(r.GetOrdinal("archived_utc"))
                    ? null
                    : DateTime.SpecifyKind(Convert.ToDateTime(r["archived_utc"]), DateTimeKind.Utc)),
            ct);
        return new PagedResult<InstanceOverview>(items, total, page, pageSize);
    }

    /// <summary>Clears the launch world, then deletes the instance, in one transaction.</summary>
    public override async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = KeyValue(db, id);
        await ExecuteAsync(db, InstanceQueries.ClearLaunchWorld, key, ct);
        var affected = await ExecuteAsync(db, InstanceQueries.Delete, key, ct);
        await transaction.CommitAsync(ct);
        return affected > 0;
    }
}
