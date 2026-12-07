namespace Planetarium.Data;

/// <summary>Bound from the "Storage" configuration section.</summary>
public class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Which database engine to use.</summary>
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.MySql;

    /// <summary>How the repositories query the database.</summary>
    public QueryMode QueryMode { get; set; } = QueryMode.Linq;

    /// <summary>Apply pending EF Core migrations when the app starts.</summary>
    public bool MigrateOnStartup { get; set; } = true;
}

public enum DatabaseProvider
{
    /// <summary>MySQL. Required by the course; replaced by SQLite afterwards.</summary>
    MySql,
    Sqlite
}

public enum QueryMode
{
    /// <summary>Hand-written SQL in the *Queries classes. Temporary, for the course.</summary>
    RawSql,

    /// <summary>EF Core LINQ queries.</summary>
    Linq
}
