namespace Planetarium.Data.Queries;

/// <summary>
/// SQL for the `worlds` table, run by <see cref="Repositories.RawSql.RawSqlWorldRepository"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public static class WorldQueries
{
    // Existing worlds first, archived ones last, each group by title.
    // SET @InstanceId = 1;
    public const string GetByInstance = """
        SELECT id, instance_id, foundry_id, title, archived_utc
        FROM worlds
        WHERE instance_id = @InstanceId
        ORDER BY CASE WHEN archived_utc IS NULL THEN 0 ELSE 1 END, title;
        """;

    // SET @Id = 1;
    public const string GetById = """
        SELECT id, instance_id, foundry_id, title, archived_utc
        FROM worlds
        WHERE id = @Id;
        """;

    // SET @InstanceId = 1;
    // SET @FoundryId = 'rime-of-the-frostmaiden';
    // SET @Title = 'Rime of the Frostmaiden';
    // SET @ArchivedUtc = NULL;
    public const string Insert = """
        INSERT INTO worlds (instance_id, foundry_id, title, archived_utc)
        VALUES (@InstanceId, @FoundryId, @Title, @ArchivedUtc);
        """;

    // Only the title and archive time change; a world is matched on its Foundry id, which never changes.
    // SET @Id = 1;
    // SET @Title = 'Rime of the Frostmaiden';
    // SET @ArchivedUtc = UTC_TIMESTAMP();
    public const string Update = """
        UPDATE worlds
        SET title = @Title,
            archived_utc = @ArchivedUtc
        WHERE id = @Id;
        """;

    // Run ClearAsLaunchWorld and Delete together in one transaction: the launch world's foreign
    // key is RESTRICT, so an instance must stop pointing at the world before it can be deleted.
    // SET @Id = 1;
    public const string ClearAsLaunchWorld = """
        UPDATE instances
        SET launch_world_id = NULL
        WHERE launch_world_id = @Id;
        """;

    // SET @Id = 1;
    public const string Delete = """
        DELETE FROM worlds
        WHERE id = @Id;
        """;
}
