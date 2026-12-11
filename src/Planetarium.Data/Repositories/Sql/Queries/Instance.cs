namespace Planetarium.Data.Repositories.Sql.Queries;

/// <summary>
/// SQL for the `instances` table, run by <see cref="SqlInstanceRepository"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public sealed class InstanceQueries : ITableQueries
{
    // SET @Id = 1;
    public static string GetById => """
        SELECT id, name, service_name, hostname, foundry_version, mode,
               licence_id, admin_key_secret, launch_world_id, created_utc, archived_utc
        FROM instances
        WHERE id = @Id;
        """;

    // Sorted by name; id breaks ties so a row never shows up on two pages.
    // SET @Skip = 0;
    // SET @Take = 50;
    public static string GetPage => """
        SELECT id, name, service_name, hostname, foundry_version, mode,
               licence_id, admin_key_secret, launch_world_id, created_utc, archived_utc
        FROM instances
        ORDER BY name, id
        LIMIT @Take OFFSET @Skip;
        """;

    public static string Count => """
        SELECT COUNT(*)
        FROM instances;
        """;

    // A new instance has no worlds yet, so it has no launch world either.
    // SET @Name = 'Rime of the Frostmaiden';
    // SET @ServiceName = 'frostmaiden';
    // SET @Hostname = 'frostmaiden.example.com';
    // SET @FoundryVersion = '14.371';
    // SET @Mode = 'Dedicated';
    // SET @LicenceId = NULL;
    // SET @AdminKeySecret = NULL;
    // SET @CreatedUtc = UTC_TIMESTAMP();
    public static string Insert => """
        INSERT INTO instances (name, service_name, hostname, foundry_version, mode,
                               licence_id, admin_key_secret, created_utc)
        VALUES (@Name, @ServiceName, @Hostname, @FoundryVersion, @Mode,
                @LicenceId, @AdminKeySecret, @CreatedUtc);
        """;

    // The composite foreign key rejects a launch world that belongs to another instance.
    // SET @Id = 1;
    // SET @Name = 'Rime of the Frostmaiden';
    // SET @ServiceName = 'frostmaiden';
    // SET @Hostname = 'frostmaiden.example.com';
    // SET @FoundryVersion = '14.371';
    // SET @Mode = 'Dedicated';
    // SET @LicenceId = 1;
    // SET @AdminKeySecret = NULL;
    // SET @LaunchWorldId = 1;
    // SET @ArchivedUtc = NULL;
    public static string Update => """
        UPDATE instances
        SET name = @Name,
            service_name = @ServiceName,
            hostname = @Hostname,
            foundry_version = @FoundryVersion,
            mode = @Mode,
            licence_id = @LicenceId,
            admin_key_secret = @AdminKeySecret,
            launch_world_id = @LaunchWorldId,
            archived_utc = @ArchivedUtc
        WHERE id = @Id;
        """;

    // Run ClearLaunchWorld first, in the same transaction: the launch world's foreign key is
    // RESTRICT. Worlds, jobs and schedules are then removed by ON DELETE CASCADE; backups and
    // events keep their rows (ON DELETE SET NULL).
    // SET @Id = 1;
    public static string Delete => """
        DELETE FROM instances
        WHERE id = @Id;
        """;

    // SET @ServiceName = 'frostmaiden';
    public static string GetByServiceName => """
        SELECT id, name, service_name, hostname, foundry_version, mode,
               licence_id, admin_key_secret, launch_world_id, created_utc, archived_utc
        FROM instances
        WHERE service_name = @ServiceName;
        """;

    // SET @Id = 1;
    public static string ClearLaunchWorld => """
        UPDATE instances
        SET launch_world_id = NULL
        WHERE id = @Id;
        """;

    // The instance list (Systems page). Search, sort and page in one query:
    // - LIKE on name, service name and hostname. The pattern is built in C# (InstanceSearch.LikePattern)
    //   with '!' as escape character, so a '%' or '_' typed by the user is matched literally.
    // - LEFT JOIN licences and the launch world: an instance may have neither.
    // - LEFT JOIN worlds + GROUP BY to count each instance's worlds (archived ones not counted).
    // - Sorting: a column name can't be a parameter, and gluing user text into ORDER BY would open
    //   for SQL injection. So @Sort is a plain value and CASE picks the column; only the CASE that
    //   matches @Sort and @Descending gives values, the others are NULL for every row and don't
    //   affect the order. name, id at the end keep the order stable between pages.
    // - @Archived = 0 lists systems in use, 1 the archived ones.
    // SET @Pattern = '%frost%';
    // SET @Archived = 0;
    // SET @Sort = 'Name';
    // SET @Descending = 0;
    // SET @Skip = 0;
    // SET @Take = 50;
    public static string Search => """
        SELECT i.id, i.name, i.service_name, i.hostname, i.foundry_version, i.created_utc, i.archived_utc,
               l.label AS licence_label,
               lw.title AS launch_world_title,
               COUNT(w.id) AS world_count
        FROM instances i
        LEFT JOIN licences l ON l.id = i.licence_id
        LEFT JOIN worlds lw ON lw.id = i.launch_world_id
        LEFT JOIN worlds w ON w.instance_id = i.id AND w.archived_utc IS NULL
        WHERE (CASE WHEN i.archived_utc IS NULL THEN 0 ELSE 1 END) = @Archived
          AND (@Pattern IS NULL
               OR i.name LIKE @Pattern ESCAPE '!'
               OR i.service_name LIKE @Pattern ESCAPE '!'
               OR i.hostname LIKE @Pattern ESCAPE '!')
        GROUP BY i.id, i.name, i.service_name, i.hostname, i.foundry_version, i.created_utc, i.archived_utc,
                 l.label, lw.title
        ORDER BY
            CASE WHEN @Sort = 'Name' AND @Descending = 0 THEN i.name END ASC,
            CASE WHEN @Sort = 'Name' AND @Descending = 1 THEN i.name END DESC,
            CASE WHEN @Sort = 'ServiceName' AND @Descending = 0 THEN i.service_name END ASC,
            CASE WHEN @Sort = 'ServiceName' AND @Descending = 1 THEN i.service_name END DESC,
            CASE WHEN @Sort = 'FoundryVersion' AND @Descending = 0 THEN i.foundry_version END ASC,
            CASE WHEN @Sort = 'FoundryVersion' AND @Descending = 1 THEN i.foundry_version END DESC,
            CASE WHEN @Sort = 'Licence' AND @Descending = 0 THEN l.label END ASC,
            CASE WHEN @Sort = 'Licence' AND @Descending = 1 THEN l.label END DESC,
            CASE WHEN @Sort = 'Worlds' AND @Descending = 0 THEN COUNT(w.id) END ASC,
            CASE WHEN @Sort = 'Worlds' AND @Descending = 1 THEN COUNT(w.id) END DESC,
            CASE WHEN @Sort = 'Created' AND @Descending = 0 THEN i.created_utc END ASC,
            CASE WHEN @Sort = 'Created' AND @Descending = 1 THEN i.created_utc END DESC,
            i.name, i.id
        LIMIT @Take OFFSET @Skip;
        """;

    // How many instances match the search (for the page count). No joins needed.
    // SET @Pattern = '%frost%';
    // SET @Archived = 0;
    public static string SearchCount => """
        SELECT COUNT(*)
        FROM instances i
        WHERE (CASE WHEN i.archived_utc IS NULL THEN 0 ELSE 1 END) = @Archived
          AND (@Pattern IS NULL
               OR i.name LIKE @Pattern ESCAPE '!'
               OR i.service_name LIKE @Pattern ESCAPE '!'
               OR i.hostname LIKE @Pattern ESCAPE '!');
        """;
}
