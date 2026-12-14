using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>
/// Worlds with the hand-written SQL in <see cref="WorldQueries"/>. The shared CRUD comes from
/// <see cref="SqlRepository{TEntity, TKey, TQueries}"/>; this class adds listing by instance and the
/// delete transaction.
/// </summary>
public sealed class SqlWorldRepository(IDbContextFactory<PlanetariumDbContext> contextFactory, ISqlDialect dialect)
    : SqlRepository<World, int, WorldQueries>(contextFactory, dialect), IWorldRepository
{
    public async Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await QueryAsync(db, WorldQueries.GetByInstance,
            new Dictionary<string, object?> { ["InstanceId"] = instanceId }, ct);
    }

    /// <summary>Clears the world as a launch world, then deletes it, in one transaction.</summary>
    public override async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = KeyValue(db, id);
        await ExecuteAsync(db, WorldQueries.ClearAsLaunchWorld, key, ct);
        var affected = await ExecuteAsync(db, WorldQueries.Delete, key, ct);
        await transaction.CommitAsync(ct);
        return affected > 0;
    }
}
