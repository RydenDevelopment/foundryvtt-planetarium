using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.RawSql;

/// <summary>World repository using the hand-written SQL in <see cref="WorldQueries"/>.</summary>
public sealed class RawSqlWorldRepository(
    IDbContextFactory<PlanetariumDbContext> contextFactory,
    ISqlDialect dialect) : IWorldRepository
{
    public async Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Worlds
            .FromSqlRaw(WorldQueries.GetByInstance, db.Param("@InstanceId", instanceId))
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<World?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var rows = await db.Worlds
            .FromSqlRaw(WorldQueries.GetById, db.Param("@Id", id))
            .AsNoTracking()
            .ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<World> AddAsync(World world, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        world.Id = await db.InsertAndGetIdAsync(dialect, WorldQueries.Insert,
        [
            db.Param("@InstanceId", world.InstanceId),
            db.Param("@FoundryId", world.FoundryId),
            db.Param("@Title", world.Title),
            db.Param("@GameSystem", world.GameSystem),
            db.Param("@IsActive", world.IsActive),
            db.Param("@LastPlayedUtc", world.LastPlayedUtc),
        ], ct);
        return world;
    }

    public async Task<bool> UpdateAsync(World world, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var affected = await db.Database.ExecuteSqlRawAsync(WorldQueries.Update,
        [
            db.Param("@Id", world.Id),
            db.Param("@FoundryId", world.FoundryId),
            db.Param("@Title", world.Title),
            db.Param("@GameSystem", world.GameSystem),
            db.Param("@IsActive", world.IsActive),
            db.Param("@LastPlayedUtc", world.LastPlayedUtc),
        ], ct);
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var affected = await db.Database.ExecuteSqlRawAsync(WorldQueries.Delete, [db.Param("@Id", id)], ct);
        return affected > 0;
    }

    public async Task<bool> SetActiveAsync(int worldId, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var instanceId = await db.ScalarAsync(WorldQueries.GetInstanceIdOfWorld, [db.Param("@WorldId", worldId)], ct);
        if (instanceId is null)
        {
            return false;
        }

        await db.Database.ExecuteSqlRawAsync(WorldQueries.SetActive,
        [
            db.Param("@InstanceId", Convert.ToInt32(instanceId)),
            db.Param("@WorldId", worldId),
        ], ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}
