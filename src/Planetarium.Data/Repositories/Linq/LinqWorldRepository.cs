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
            .OrderByDescending(w => w.IsActive)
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

        existing.FoundryId = world.FoundryId;
        existing.Title = world.Title;
        existing.GameSystem = world.GameSystem;
        existing.IsActive = world.IsActive;
        existing.LastPlayedUtc = world.LastPlayedUtc;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Worlds.Where(w => w.Id == id).ExecuteDeleteAsync(ct) > 0;
    }

    public async Task<bool> SetActiveAsync(int worldId, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var world = await db.Worlds.SingleOrDefaultAsync(w => w.Id == worldId, ct);
        if (world is null)
        {
            return false;
        }

        var siblings = await db.Worlds.Where(w => w.InstanceId == world.InstanceId).ToListAsync(ct);
        foreach (var sibling in siblings)
        {
            sibling.IsActive = sibling.Id == worldId;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }
}
