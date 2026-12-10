namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// The six hand-written queries every table needs for the shared CRUD operations in
/// <see cref="SqlRepository{TEntity, TKey, TQueries}"/>. Each table's queries class implements it,
/// e.g. <see cref="LicenceQueries"/>, and may add its own queries next to them.
/// Parameter names are the entity's property names (<c>@FoundryVersion</c>), plus <c>@Skip</c>
/// and <c>@Take</c> for paging; the repository fills them in from the entity.
/// </summary>
public interface ITableQueries
{
    /// <summary>One row by its key, e.g. <c>WHERE id = @Id</c>.</summary>
    static abstract string GetById { get; }

    /// <summary>
    /// One page, ending in <c>LIMIT @Take OFFSET @Skip</c>. Ordered by the key, like the generic LINQ
    /// repository, so both query modes return the same rows. Another order (e.g. instances by name)
    /// needs the entity's own repository, which overrides the LINQ order too.
    /// </summary>
    static abstract string GetPage { get; }

    /// <summary><c>SELECT COUNT(*)</c> over the whole table, for the page count.</summary>
    static abstract string Count { get; }

    static abstract string Insert { get; }

    /// <summary>Every column except the key and <c>created_utc</c>.</summary>
    static abstract string Update { get; }

    static abstract string Delete { get; }
}
