using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>
/// The shared CRUD operations, running the hand-written SQL of one table (<typeparamref name="TQueries"/>).
/// The SQL is never generated: this class only runs it and fills in its parameters. Each
/// <c>@Name</c> in the SQL gets the value of the entity's property with that name (converted the
/// way EF stores it, e.g. an enum as text), so values always travel as parameters.
/// An entity that only needs CRUD needs no class of its own, only its queries class.
/// </summary>
public partial class SqlRepository<TEntity, TKey, TQueries>(
    IDbContextFactory<PlanetariumDbContext> contextFactory,
    ISqlDialect dialect) : IRepository<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
    where TQueries : ITableQueries
{
    protected IDbContextFactory<PlanetariumDbContext> ContextFactory { get; } = contextFactory;

    protected ISqlDialect Dialect { get; } = dialect;

    public virtual async Task<TEntity?> GetByIdAsync(TKey id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        var rows = await QueryAsync(db, TQueries.GetById, KeyValue(db, id), ct);
        return rows.SingleOrDefault();
    }

    public virtual async Task<PagedResult<TEntity>> GetPageAsync(
        int page = 1, int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(TQueries.Count, [], ct));
        var items = await QueryAsync(db, TQueries.GetPage, new Dictionary<string, object?>
        {
            ["Skip"] = Paging.Skip(page, pageSize),
            ["Take"] = pageSize,
        }, ct);
        return new PagedResult<TEntity>(items, total, page, pageSize);
    }

    public virtual async Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default)
    {
        Timestamps.OnAdd(entity);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        var parameters = Parameters(db, TQueries.Insert, entity);

        var key = KeyProperty(db);
        if (key.ValueGenerated == ValueGenerated.OnAdd && key.ClrType == typeof(int))
        {
            // Auto-increment key: read the new id back on the same connection.
            var id = await db.InsertAndGetIdAsync(Dialect, TQueries.Insert, parameters, ct);
            key.PropertyInfo!.SetValue(entity, id);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(TQueries.Insert, parameters, ct);
        }

        return entity;
    }

    public virtual async Task<bool> UpdateAsync(TEntity entity, CancellationToken ct = default)
    {
        Timestamps.OnUpdate(entity);
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await db.Database.ExecuteSqlRawAsync(TQueries.Update, Parameters(db, TQueries.Update, entity), ct) > 0;
    }

    public virtual async Task<bool> DeleteAsync(TKey id, CancellationToken ct = default)
    {
        await using var db = await ContextFactory.CreateDbContextAsync(ct);
        return await ExecuteAsync(db, TQueries.Delete, KeyValue(db, id), ct) > 0;
    }

    /// <summary>Runs a SELECT that returns <typeparamref name="TEntity"/> rows.</summary>
    protected static Task<List<TEntity>> QueryAsync(
        PlanetariumDbContext db, string sql, IReadOnlyDictionary<string, object?> values, CancellationToken ct) =>
        db.Set<TEntity>().FromSqlRaw(sql, Parameters(db, sql, values: values)).AsNoTracking().ToListAsync(ct);

    /// <summary>Runs an INSERT, UPDATE or DELETE and returns the number of rows it changed.</summary>
    protected static Task<int> ExecuteAsync(
        PlanetariumDbContext db, string sql, IReadOnlyDictionary<string, object?> values, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync(sql, Parameters(db, sql, values: values), ct);

    /// <summary>The key as a named value, e.g. { "Id": 3 } or { "Name": "licence/1/key" }.</summary>
    protected static Dictionary<string, object?> KeyValue(PlanetariumDbContext db, TKey id) =>
        new() { [KeyProperty(db).Name] = id };

    /// <summary>
    /// One parameter for every <c>@Name</c> in the SQL: from <paramref name="values"/> if given there,
    /// otherwise from the entity's property with that name. A name with no value is a bug in the
    /// SQL, so it throws instead of sending NULL.
    /// </summary>
    protected static DbParameter[] Parameters(
        PlanetariumDbContext db, string sql, TEntity? entity = null, IReadOnlyDictionary<string, object?>? values = null)
    {
        var entityType = db.Model.FindEntityType(typeof(TEntity))!;
        return ParameterName().Matches(sql)
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .Select(name =>
            {
                if (values is not null && values.TryGetValue(name, out var value))
                {
                    return db.Param($"@{name}", value);
                }

                var property = entityType.FindProperty(name);
                if (entity is null || property?.PropertyInfo is null)
                {
                    throw new InvalidOperationException($"No value for @{name} in: {sql}");
                }

                var raw = property.PropertyInfo.GetValue(entity);
                var converter = property.GetValueConverter() ?? property.GetTypeMapping().Converter;
                return db.Param($"@{name}", raw is null || converter is null ? raw : converter.ConvertToProvider(raw));
            })
            .ToArray();
    }

    private static IProperty KeyProperty(PlanetariumDbContext db) =>
        db.Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties.Single();

    [GeneratedRegex(@"@([A-Za-z][A-Za-z0-9]*)")]
    private static partial Regex ParameterName();
}
