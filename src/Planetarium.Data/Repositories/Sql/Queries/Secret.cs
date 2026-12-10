namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// SQL for the `secrets` table, keyed by name. Run by the generic
/// <see cref="SqlRepository{TEntity, TKey, TQueries}"/>. Values are encrypted by the app before they
/// get here; this SQL never sees plain text.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public sealed class SecretQueries : ITableQueries
{
    // SET @Name = 'licence/main/key';
    public static string GetById => """
        SELECT name, value_encrypted, updated_utc
        FROM secrets
        WHERE name = @Name;
        """;

    // SET @Skip = 0;
    // SET @Take = 50;
    public static string GetPage => """
        SELECT name, value_encrypted, updated_utc
        FROM secrets
        ORDER BY name
        LIMIT @Take OFFSET @Skip;
        """;

    public static string Count => """
        SELECT COUNT(*)
        FROM secrets;
        """;

    // SET @Name = 'licence/main/key';
    // SET @ValueEncrypted = 'CfDJ8...';
    // SET @UpdatedUtc = UTC_TIMESTAMP();
    public static string Insert => """
        INSERT INTO secrets (name, value_encrypted, updated_utc)
        VALUES (@Name, @ValueEncrypted, @UpdatedUtc);
        """;

    // SET @Name = 'licence/main/key';
    // SET @ValueEncrypted = 'CfDJ8...';
    // SET @UpdatedUtc = UTC_TIMESTAMP();
    public static string Update => """
        UPDATE secrets
        SET value_encrypted = @ValueEncrypted,
            updated_utc = @UpdatedUtc
        WHERE name = @Name;
        """;

    // Fails while a licence, instance, destination or notification target uses it (ON DELETE RESTRICT).
    // SET @Name = 'licence/main/key';
    public static string Delete => """
        DELETE FROM secrets
        WHERE name = @Name;
        """;
}
