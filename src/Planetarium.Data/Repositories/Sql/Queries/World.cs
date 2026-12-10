namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// SQL for the `worlds` table, run by <see cref="SqlWorldRepository"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public sealed class WorldQueries : ITableQueries
{
    // SET @Id = 1;
    public static string GetById => """
        SELECT id, instance_id, foundry_id, title, archived_utc
        FROM worlds
        WHERE id = @Id;
        """;

    // SET @Skip = 0;
    // SET @Take = 50;
    public static string GetPage => """
        SELECT id, instance_id, foundry_id, title, archived_utc
        FROM worlds
        ORDER BY id
        LIMIT @Take OFFSET @Skip;
        """;

    public static string Count => """
        SELECT COUNT(*)
        FROM worlds;
        """;

    // SET @InstanceId = 1;
    // SET @FoundryId = 'rime-of-the-frostmaiden';
    // SET @Title = 'Rime of the Frostmaiden';
    // SET @ArchivedUtc = NULL;
    public static string Insert => """
        INSERT INTO worlds (instance_id, foundry_id, title, archived_utc)
        VALUES (@InstanceId, @FoundryId, @Title, @ArchivedUtc);
        """;

    // A world never moves to another instance, so instance_id is not updated.
    // SET @Id = 1;
    // SET @FoundryId = 'rime-of-the-frostmaiden';
    // SET @Title = 'Rime of the Frostmaiden';
    // SET @ArchivedUtc = UTC_TIMESTAMP();
    public static string Update => """
        UPDATE worlds
        SET foundry_id = @FoundryId,
            title = @Title,
            archived_utc = @ArchivedUtc
        WHERE id = @Id;
        """;

    // Run ClearAsLaunchWorld first, in the same transaction: the launch world's foreign key is
    // RESTRICT, so an instance must stop pointing at the world before it can be deleted.
    // SET @Id = 1;
    public static string Delete => """
        DELETE FROM worlds
        WHERE id = @Id;
        """;

    // Existing worlds first, archived ones last, each group by title.
    // SET @InstanceId = 1;
    public static string GetByInstance => """
        SELECT id, instance_id, foundry_id, title, archived_utc
        FROM worlds
        WHERE instance_id = @InstanceId
        ORDER BY CASE WHEN archived_utc IS NULL THEN 0 ELSE 1 END, title;
        """;

    // SET @Id = 1;
    public static string ClearAsLaunchWorld => """
        UPDATE instances
        SET launch_world_id = NULL
        WHERE launch_world_id = @Id;
        """;
}
