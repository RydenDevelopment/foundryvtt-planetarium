using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>
/// Instances with EF Core LINQ. The shared CRUD comes from <see cref="LinqRepository{TEntity, TKey}"/>;
/// this class sorts pages by name and adds the lookup by service name and the delete transaction.
/// </summary>
public sealed class LinqInstanceRepository(IDbContextFactory<PlanetariumDbContext> contextFactory)
    : LinqRepository<Instance, int>(contextFactory), IInstanceRepository
{
    public async Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await db.Instances.AsNoTracking().SingleOrDefaultAsync(i => i.ServiceName == serviceName, ct);
    }

    /// <summary>Clears the launch world, then deletes the instance, in one transaction.</summary>
    public override async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The launch world's foreign key is RESTRICT, so clear it first. Worlds, jobs and schedules
        // are then removed by ON DELETE CASCADE.
        await db.Instances.Where(i => i.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.LaunchWorldId, (int?)null), ct);
        var deleted = await db.Instances.Where(i => i.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted > 0;
    }

    protected override IOrderedQueryable<Instance> OrderForPage(PlanetariumDbContext db, IQueryable<Instance> query) =>
        query.OrderBy(i => i.Name).ThenBy(i => i.Id);
}
