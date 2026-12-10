using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>World repository using EF Core LINQ queries.</summary>
public sealed class LinqWorldRepository(IDbContextFactory<PlanetariumDbContext> contextFactory)
    : IWorldRepository
{
    public async Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Worlds.AsNoTracking()
            .Where(w => w.InstanceId == instanceId)
            .OrderBy(w => w.ArchivedUtc == null ? 0 : 1)
            .ThenBy(w => w.Title)
            .ToListAsync(ct);
    }

    public async Task<World?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Worlds.AsNoTracking().SingleOrDefaultAsync(w => w.Id == id, ct);
    }

    public async Task<World> AddAsync(World world, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        db.Worlds.Add(world);
        await db.SaveChangesAsync(ct);
        return world;
    }

    public async Task<bool> UpdateAsync(World world, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var existing = await db.Worlds.SingleOrDefaultAsync(w => w.Id == world.Id, ct);
        if (existing is null)
        {
            return false;
        }

        existing.Title = world.Title;
        existing.ArchivedUtc = world.ArchivedUtc;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The launch world's foreign key is RESTRICT, so stop pointing at this world first.
        await db.Instances.Where(i => i.LaunchWorldId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.LaunchWorldId, (int?)null), ct);
        var deleted = await db.Worlds.Where(w => w.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted > 0;
    }
}
