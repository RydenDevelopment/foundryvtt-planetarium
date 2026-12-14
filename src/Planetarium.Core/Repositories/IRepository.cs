namespace Planetarium.Core.Repositories;

/// <summary>
/// The CRUD operations every entity shares. Entities that need more (search, transactions)
/// get their own interface that extends this one, e.g. <see cref="IInstanceRepository"/>.
/// </summary>
/// <typeparam name="TEntity">The entity, e.g. <c>Licence</c>.</typeparam>
/// <typeparam name="TKey">Its primary key: <c>int</c> for most tables, <c>string</c> for secrets and settings.</typeparam>
public interface IRepository<TEntity, in TKey>
    where TEntity : class
    where TKey : notnull
{
    Task<TEntity?> GetByIdAsync(TKey id, CancellationToken ct = default);

    /// <summary>
    /// One page of rows in a stable order (by key, unless the entity's repository says otherwise).
    /// There is no "get all": the page size is capped at <see cref="Paging.MaxPageSize"/>.
    /// </summary>
    /// <param name="page">1-based page number; values below 1 mean page 1.</param>
    /// <param name="pageSize">Rows per page; out-of-range values are clamped (see <see cref="Paging"/>).</param>
    Task<PagedResult<TEntity>> GetPageAsync(int page = 1, int pageSize = Paging.DefaultPageSize, CancellationToken ct = default);

    /// <summary>
    /// Inserts the entity and sets its generated key, if it has one. Sets <c>CreatedUtc</c> (if empty)
    /// and <c>UpdatedUtc</c>, for entities that have them.
    /// </summary>
    Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default);

    /// <summary>
    /// Updates every column except the key and <c>created_utc</c> (set once, on insert).
    /// Sets <c>UpdatedUtc</c>, for entities that have it.
    /// </summary>
    /// <returns>False if no row with that key exists.</returns>
    Task<bool> UpdateAsync(TEntity entity, CancellationToken ct = default);

    /// <returns>False if no row with that key exists.</returns>
    Task<bool> DeleteAsync(TKey id, CancellationToken ct = default);
}
