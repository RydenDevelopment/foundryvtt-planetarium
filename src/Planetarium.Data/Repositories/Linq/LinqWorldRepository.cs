using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>
/// Worlds with EF Core LINQ. The shared CRUD comes from <see cref="LinqRepository{TEntity, TKey}"/>;
/// this class adds listing by instance and the delete transaction.
/// </summary>
public sealed class LinqWorldRepository(IDbContextFactory<PlanetariumDbContext> contextFactory)
    : LinqRepository<World, int>(contextFactory), IWorldRepository
{
    public async Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await db.Worlds.AsNoTracking()
            .Where(w => w.InstanceId == instanceId)
            .OrderBy(w => w.ArchivedUtc == null ? 0 : 1)
            .ThenBy(w => w.Title)
            .ToListAsync(ct);
    }

    /// <summary>Clears the world as a launch world, then deletes it, in one transaction.</summary>
    public override async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The launch world's foreign key is RESTRICT, so stop pointing at this world first.
        await db.Instances.Where(i => i.LaunchWorldId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.LaunchWorldId, (int?)null), ct);
        var deleted = await db.Worlds.Where(w => w.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted > 0;
    }
}
