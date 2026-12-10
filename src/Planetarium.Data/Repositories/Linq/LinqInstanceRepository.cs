using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>Instance repository using EF Core LINQ queries.</summary>
public sealed class LinqInstanceRepository(IDbContextFactory<PlanetariumDbContext> contextFactory)
    : IInstanceRepository
{
    public async Task<IReadOnlyList<Instance>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Instances.AsNoTracking().OrderBy(i => i.Name).ToListAsync(ct);
    }

    public async Task<Instance?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Instances.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct);
    }

    public async Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        return await db.Instances.AsNoTracking().SingleOrDefaultAsync(i => i.ServiceName == serviceName, ct);
    }

    public async Task<Instance> AddAsync(Instance instance, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        if (instance.CreatedUtc == default)
        {
            instance.CreatedUtc = DateTime.UtcNow;
        }

        db.Instances.Add(instance);
        await db.SaveChangesAsync(ct);
        return instance;
    }

    public async Task<bool> UpdateAsync(Instance instance, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var existing = await db.Instances.SingleOrDefaultAsync(i => i.Id == instance.Id, ct);
        if (existing is null)
        {
            return false;
        }

        existing.Name = instance.Name;
        existing.ServiceName = instance.ServiceName;
        existing.Hostname = instance.Hostname;
        existing.FoundryVersion = instance.FoundryVersion;
        existing.Mode = instance.Mode;
        existing.LicenceId = instance.LicenceId;
        existing.AdminKeySecret = instance.AdminKeySecret;
        existing.LaunchWorldId = instance.LaunchWorldId;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The launch world's foreign key is RESTRICT, so clear it first. Worlds, jobs and schedules
        // are then removed by ON DELETE CASCADE.
        await db.Instances.Where(i => i.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.LaunchWorldId, (int?)null), ct);
        var deleted = await db.Instances.Where(i => i.Id == id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted > 0;
    }
}
