using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>
/// Instances with EF Core LINQ. The shared CRUD comes from <see cref="LinqRepository{TEntity, TKey}"/>;
/// this class sorts pages by name and adds the lookup by service name, the search and the delete transaction.
/// </summary>
public sealed class LinqInstanceRepository(IDbContextFactory<PlanetariumDbContext> contextFactory)
    : LinqRepository<Instance, int>(contextFactory), IInstanceRepository
{
    public async Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await db.Instances.AsNoTracking().SingleOrDefaultAsync(i => i.ServiceName == serviceName, ct);
    }

    public async Task<PagedResult<InstanceOverview>> SearchAsync(InstanceSearch search, CancellationToken ct = default)
    {
        var (page, pageSize) = Paging.Normalize(search.Page, search.PageSize);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);

        var query = db.Instances.AsNoTracking().Where(i => (i.ArchivedUtc != null) == search.Archived);
        if (!string.IsNullOrWhiteSpace(search.Text))
        {
            // Contains on lower-cased text: case-insensitive on both databases, and % or _ are
            // plain characters (EF sends the text as a parameter).
            var text = search.Text.Trim().ToLower();
            query = query.Where(i => i.Name.ToLower().Contains(text)
                || i.ServiceName.ToLower().Contains(text)
                || (i.Hostname != null && i.Hostname.ToLower().Contains(text)));
        }

        // Sort before projecting: EF can order by entity members, not by the record's.
        var ordered = (search.Sort, search.Descending) switch
        {
            (InstanceSort.ServiceName, false) => query.OrderBy(i => i.ServiceName),
            (InstanceSort.ServiceName, true) => query.OrderByDescending(i => i.ServiceName),
            (InstanceSort.FoundryVersion, false) => query.OrderBy(i => i.FoundryVersion),
            (InstanceSort.FoundryVersion, true) => query.OrderByDescending(i => i.FoundryVersion),
            (InstanceSort.Licence, false) => query.OrderBy(i => i.Licence!.Label),
            (InstanceSort.Licence, true) => query.OrderByDescending(i => i.Licence!.Label),
            (InstanceSort.Worlds, false) => query.OrderBy(i => i.Worlds.Count(w => w.ArchivedUtc == null)),
            (InstanceSort.Worlds, true) => query.OrderByDescending(i => i.Worlds.Count(w => w.ArchivedUtc == null)),
            (InstanceSort.Created, false) => query.OrderBy(i => i.CreatedUtc),
            (InstanceSort.Created, true) => query.OrderByDescending(i => i.CreatedUtc),
            (_, true) => query.OrderByDescending(i => i.Name),
            _ => query.OrderBy(i => i.Name),
        };

        var total = await query.CountAsync(ct);
        var items = await ordered.ThenBy(i => i.Name).ThenBy(i => i.Id)
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .Select(i => new InstanceOverview(
                i.Id, i.Name, i.ServiceName, i.Hostname, i.FoundryVersion,
                i.Licence != null ? i.Licence.Label : null,
                i.LaunchWorld != null ? i.LaunchWorld.Title : null,
                i.Worlds.Count(w => w.ArchivedUtc == null),
                i.CreatedUtc,
                i.ArchivedUtc))
            .ToListAsync(ct);
        return new PagedResult<InstanceOverview>(items, total, page, pageSize);
    }

    /// <summary>The instance and its new keys in one SaveChanges, which EF runs as one transaction.</summary>
    public async Task<Instance> AddWithKeysAsync(Instance instance, NewSystemKeys keys, CancellationToken ct = default)
    {
        Timestamps.OnAdd(instance);
        var now = instance.CreatedUtc;
        await using var db = await ContextFactory.CreateDbContextAsync(ct);

        if (keys.AdminKey is { } adminKey)
        {
            db.Secrets.Add(new Secret { Name = adminKey.Name, ValueEncrypted = adminKey.ValueEncrypted, UpdatedUtc = now });
            instance.AdminKeySecret = adminKey.Name;
        }

        if (keys.Licence is { } licence)
        {
            db.Secrets.Add(new Secret { Name = licence.Key.Name, ValueEncrypted = licence.Key.ValueEncrypted, UpdatedUtc = now });
            // Linked through the navigation, so EF inserts the licence first and fills in LicenceId.
            instance.Licence = new Licence { Label = licence.Label, KeySecret = licence.Key.Name, CreatedUtc = now };
        }

        db.Instances.Add(instance);
        await db.SaveChangesAsync(ct);
        instance.Licence = null; // keep the returned instance like AddAsync's: ids only
        return instance;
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
