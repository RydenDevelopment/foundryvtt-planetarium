namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// SQL for the `settings` table, keyed by name. Run by the generic
/// <see cref="SqlRepository{TEntity, TKey, TQueries}"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public sealed class SettingQueries : ITableQueries
{
    // SET @Name = 'ui.theme';
    public static string GetById => """
        SELECT name, value, updated_utc
        FROM settings
        WHERE name = @Name;
        """;

    // SET @Skip = 0;
    // SET @Take = 50;
    public static string GetPage => """
        SELECT name, value, updated_utc
        FROM settings
        ORDER BY name
        LIMIT @Take OFFSET @Skip;
        """;

    public static string Count => """
        SELECT COUNT(*)
        FROM settings;
        """;

    // SET @Name = 'ui.theme';
    // SET @Value = 'dark';
    // SET @UpdatedUtc = UTC_TIMESTAMP();
    public static string Insert => """
        INSERT INTO settings (name, value, updated_utc)
        VALUES (@Name, @Value, @UpdatedUtc);
        """;

    // SET @Name = 'ui.theme';
    // SET @Value = 'light';
    // SET @UpdatedUtc = UTC_TIMESTAMP();
    public static string Update => """
        UPDATE settings
        SET value = @Value,
            updated_utc = @UpdatedUtc
        WHERE name = @Name;
        """;

    // SET @Name = 'ui.theme';
    public static string Delete => """
        DELETE FROM settings
        WHERE name = @Name;
        """;
}
