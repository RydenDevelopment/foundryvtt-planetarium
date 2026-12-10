using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>
/// Instances with the hand-written SQL in <see cref="InstanceQueries"/>. The shared CRUD comes from
/// <see cref="SqlRepository{TEntity, TKey, TQueries}"/>; this class adds the lookup by service name
/// and the delete transaction.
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
