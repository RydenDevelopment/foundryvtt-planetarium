namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// SQL for the `licences` table. Licences only need the shared CRUD, so this class is all they
/// need: it is run by the generic <see cref="SqlRepository{TEntity, TKey, TQueries}"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public sealed class LicenceQueries : ITableQueries
{
    // SET @Id = 1;
    public static string GetById => """
        SELECT id, label, key_secret, created_utc
        FROM licences
        WHERE id = @Id;
        """;

    // SET @Skip = 0;
    // SET @Take = 50;
    public static string GetPage => """
        SELECT id, label, key_secret, created_utc
        FROM licences
        ORDER BY id
        LIMIT @Take OFFSET @Skip;
        """;

    public static string Count => """
        SELECT COUNT(*)
        FROM licences;
        """;

    // The secret named by @KeySecret must exist first (foreign key).
    // SET @Label = 'Main licence';
    // SET @KeySecret = 'licence/main/key';
    // SET @CreatedUtc = UTC_TIMESTAMP();
    public static string Insert => """
        INSERT INTO licences (label, key_secret, created_utc)
        VALUES (@Label, @KeySecret, @CreatedUtc);
        """;

    // SET @Id = 1;
    // SET @Label = 'Main licence';
    // SET @KeySecret = 'licence/main/key';
    public static string Update => """
        UPDATE licences
        SET label = @Label,
            key_secret = @KeySecret
        WHERE id = @Id;
        """;

    // Fails while an instance still uses the licence (ON DELETE RESTRICT).
    // SET @Id = 1;
    public static string Delete => """
        DELETE FROM licences
        WHERE id = @Id;
        """;
}
