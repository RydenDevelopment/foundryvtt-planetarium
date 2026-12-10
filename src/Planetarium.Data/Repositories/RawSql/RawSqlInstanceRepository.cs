using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.RawSql.Queries;

namespace Planetarium.Data.Repositories.RawSql;

/// <summary>Instance repository using the hand-written SQL in <see cref="InstanceQueries"/>.</summary>
public sealed class RawSqlInstanceRepository(
    IDbContextFactory<PlanetariumDbContext> contextFactory,
    ISqlDialect dialect) : IInstanceRepository
{
    public async Task<IReadOnlyList<Instance>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Instances.FromSqlRaw(InstanceQueries.GetAll).AsNoTracking().ToListAsync(ct);
    }

    public async Task<Instance?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var rows = await db.Instances
            .FromSqlRaw(InstanceQueries.GetById, db.Param("@Id", id))
            .AsNoTracking()
            .ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var rows = await db.Instances
            .FromSqlRaw(InstanceQueries.GetByServiceName, db.Param("@ServiceName", serviceName))
            .AsNoTracking()
            .ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public async Task<Instance> AddAsync(Instance instance, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        if (instance.CreatedUtc == default)
        {
            instance.CreatedUtc = DateTime.UtcNow;
        }

        instance.Id = await db.InsertAndGetIdAsync(dialect, InstanceQueries.Insert,
        [
            db.Param("@Name", instance.Name),
            db.Param("@ServiceName", instance.ServiceName),
            db.Param("@Hostname", instance.Hostname),
            db.Param("@FoundryVersion", instance.FoundryVersion),
            db.Param("@Mode", instance.Mode.ToString()),
            db.Param("@LicenceId", instance.LicenceId),
            db.Param("@AdminKeySecret", instance.AdminKeySecret),
            db.Param("@CreatedUtc", instance.CreatedUtc),
        ], ct);
        return instance;
    }

    public async Task<bool> UpdateAsync(Instance instance, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var affected = await db.Database.ExecuteSqlRawAsync(InstanceQueries.Update,
        [
            db.Param("@Id", instance.Id),
            db.Param("@Name", instance.Name),
            db.Param("@ServiceName", instance.ServiceName),
            db.Param("@Hostname", instance.Hostname),
            db.Param("@FoundryVersion", instance.FoundryVersion),
            db.Param("@Mode", instance.Mode.ToString()),
            db.Param("@LicenceId", instance.LicenceId),
            db.Param("@AdminKeySecret", instance.AdminKeySecret),
            db.Param("@LaunchWorldId", instance.LaunchWorldId),
        ], ct);
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(InstanceQueries.ClearLaunchWorld, [db.Param("@Id", id)], ct);
        var affected = await db.Database.ExecuteSqlRawAsync(InstanceQueries.Delete, [db.Param("@Id", id)], ct);
        await transaction.CommitAsync(ct);
        return affected > 0;
    }
}
