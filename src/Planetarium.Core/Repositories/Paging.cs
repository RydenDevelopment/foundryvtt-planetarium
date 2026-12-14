namespace Planetarium.Core.Repositories;

/// <summary>Page size rules shared by every repository.</summary>
public static class Paging
{
    public const int DefaultPageSize = 50;

    /// <summary>The most rows one call can return, so nothing ever loads a whole table.</summary>
    public const int MaxPageSize = 200;

    /// <summary>Clamps a requested page and page size to valid values.</summary>
    public static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (Math.Max(page, 1), pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize));

    /// <summary>The number of rows to skip for a (normalized) page.</summary>
    public static int Skip(int page, int pageSize) => (page - 1) * pageSize;
}

/// <summary>One page of results plus what a UI needs to show "page 2 of 7".</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int PageCount => TotalCount == 0 ? 1 : (TotalCount + PageSize - 1) / PageSize;

    public bool HasPrevious => Page > 1;

    public bool HasNext => Page < PageCount;
}
