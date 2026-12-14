using Microsoft.Extensions.Configuration;

namespace Planetarium.Data;

/// <summary>Bound from the "Storage" configuration section.</summary>
public class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>The name <see cref="QueryMode.Sql"/> had in 0.1.0; still accepted so old configs keep working.</summary>
    private const string LegacySqlQueryMode = "RawSql";

    /// <summary>Which database engine to use.</summary>
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.MySql;

    /// <summary>How the repositories query the database.</summary>
    public QueryMode QueryMode { get; set; } = QueryMode.Linq;

    /// <summary>Apply pending EF Core migrations when the app starts.</summary>
    public bool MigrateOnStartup { get; set; } = true;

    /// <summary>Reads the "Storage" section, accepting the old query mode name "RawSql" as <see cref="QueryMode.Sql"/>.</summary>
    public static StorageOptions Read(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        if (string.Equals(section[nameof(QueryMode)], LegacySqlQueryMode, StringComparison.OrdinalIgnoreCase))
        {
            configuration = new ConfigurationBuilder()
                .AddConfiguration(configuration)
                .AddInMemoryCollection([new($"{SectionName}:{nameof(QueryMode)}", nameof(QueryMode.Sql))])
                .Build();
            section = configuration.GetSection(SectionName);
        }

        return section.Get<StorageOptions>() ?? new StorageOptions();
    }
}

public enum DatabaseProvider
{
    /// <summary>MySQL. Required by the course; replaced by SQLite afterwards.</summary>
    MySql,
    Sqlite
}

public enum QueryMode
{
    /// <summary>Hand-written SQL in Repositories/Sql/Queries. Temporary, for the course. Called "RawSql" in 0.1.0.</summary>
    Sql,

    /// <summary>EF Core LINQ queries.</summary>
    Linq
}
