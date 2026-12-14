namespace Planetarium.Core.Repositories;

/// <summary>Columns the instance list can be sorted by. Fixed list: never a column name from user input.</summary>
public enum InstanceSort
{
    Name,
    ServiceName,
    FoundryVersion,
    Licence,
    Worlds,
    Created,
}

/// <summary>A search of the instance list: text to find, sort order and page.</summary>
/// <param name="Text">Matched (LIKE, anywhere) against name, service name and hostname. Empty = all.</param>
/// <param name="Archived">False: systems in use. True: archived systems.</param>
public sealed record InstanceSearch(
    string? Text = null,
    InstanceSort Sort = InstanceSort.Name,
    bool Descending = false,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    bool Archived = false)
{
    /// <summary>The LIKE pattern for <see cref="Text"/>, or null for no filter. '!' escapes the wildcards % and _.</summary>
    public string? LikePattern => string.IsNullOrWhiteSpace(Text)
        ? null
        : "%" + Text.Trim().Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
}

/// <summary>One row of the instance list: the instance with its licence, launch world and world count.</summary>
public sealed record InstanceOverview(
    int Id,
    string Name,
    string ServiceName,
    string? Hostname,
    string FoundryVersion,
    string? LicenceLabel,
    string? LaunchWorldTitle,
    int WorldCount,
    DateTime CreatedUtc,
    DateTime? ArchivedUtc);
