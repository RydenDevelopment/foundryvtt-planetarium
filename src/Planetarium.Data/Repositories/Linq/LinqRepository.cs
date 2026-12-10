using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>
/// The shared CRUD operations as EF Core LINQ queries, for any entity with a single-column key.
/// Registered as an open generic, so an entity that only needs CRUD needs no class of its own.
/// </summary>
public class LinqRepository<TEntity, TKey>(IDbContextFactory<PlanetariumDbContext> contextFactory)
    : IRepository<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    protected IDbContextFactory<PlanetariumDbContext> ContextFactory { get; } = contextFactory;

    public virtual async Task<TEntity?> GetByIdAsync(TKey id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await db.Set<TEntity>().AsNoTracking().SingleOrDefaultAsync(HasKey(db, id), ct);
    }

    public virtual async Task<PagedResult<TEntity>> GetPageAsync(
        int page = 1, int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        var set = db.Set<TEntity>().AsNoTracking();

        var total = await set.CountAsync(ct);
        var items = await OrderForPage(db, set)
            .Skip(Paging.Skip(page, pageSize))
            .Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<TEntity>(items, total, page, pageSize);
    }

    public virtual async Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default)
    {
        Timestamps.OnAdd(entity);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        db.Set<TEntity>().Add(entity);
        await db.SaveChangesAsync(ct);
        return entity;
    }

    public virtual async Task<bool> UpdateAsync(TEntity entity, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        var id = (TKey)KeyProperty(db).PropertyInfo!.GetValue(entity)!;
        var existing = await db.Set<TEntity>().SingleOrDefaultAsync(HasKey(db, id), ct);
        if (existing is null)
        {
            return false;
        }

        Timestamps.OnUpdate(entity);
        var entry = db.Entry(existing);
        entry.CurrentValues.SetValues(entity);
        if (entry.Metadata.FindProperty(Timestamps.Created) is not null)
        {
            entry.Property(Timestamps.Created).IsModified = false;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    public virtual async Task<bool> DeleteAsync(TKey id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await db.Set<TEntity>().Where(HasKey(db, id)).ExecuteDeleteAsync(ct) > 0;
    }

    /// <summary>The order pages are returned in. Default: by key. Override to sort differently.</summary>
    protected virtual IOrderedQueryable<TEntity> OrderForPage(PlanetariumDbContext db, IQueryable<TEntity> query)
    {
        var keyName = KeyProperty(db).Name;
        return query.OrderBy(e => EF.Property<TKey>(e, keyName));
    }

    /// <summary>The filter "key = id", with id sent as a query parameter.</summary>
    protected static Expression<Func<TEntity, bool>> HasKey(PlanetariumDbContext db, TKey id)
    {
        var entity = Expression.Parameter(typeof(TEntity), "e");
        var key = Expression.Call(typeof(EF), nameof(EF.Property), [typeof(TKey)],
            entity, Expression.Constant(KeyProperty(db).Name));
        // Reading the id from an object (not a constant) makes EF send it as a parameter.
        var value = Expression.Property(Expression.Constant(new KeyValue(id)), nameof(KeyValue.Value));
        return Expression.Lambda<Func<TEntity, bool>>(Expression.Equal(key, value), entity);
    }

    private static Microsoft.EntityFrameworkCore.Metadata.IProperty KeyProperty(PlanetariumDbContext db) =>
        db.Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties.Single();

    private sealed record KeyValue(TKey Value);
}
