namespace Planetarium.Data.Repositories.RawSql.Queries;

/// <summary>
/// SQL for the `instances` table, run by <see cref="RawSqlInstanceRepository"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public static class InstanceQueries
{
    public const string GetAll = """
        SELECT id, name, service_name, hostname, foundry_version, mode,
               licence_id, admin_key_secret, launch_world_id, created_utc
        FROM instances
        ORDER BY name;
        """;

    // SET @Id = 1;
    public const string GetById = """
        SELECT id, name, service_name, hostname, foundry_version, mode,
               licence_id, admin_key_secret, launch_world_id, created_utc
        FROM instances
        WHERE id = @Id;
        """;

    // SET @ServiceName = 'frostmaiden';
    public const string GetByServiceName = """
        SELECT id, name, service_name, hostname, foundry_version, mode,
               licence_id, admin_key_secret, launch_world_id, created_utc
        FROM instances
        WHERE service_name = @ServiceName;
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
    public const string Insert = """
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
    public const string Update = """
        UPDATE instances
        SET name = @Name,
            service_name = @ServiceName,
            hostname = @Hostname,
            foundry_version = @FoundryVersion,
            mode = @Mode,
            licence_id = @LicenceId,
            admin_key_secret = @AdminKeySecret,
            launch_world_id = @LaunchWorldId
        WHERE id = @Id;
        """;

    // Run ClearLaunchWorld and Delete together in one transaction. The launch world's foreign key
    // is RESTRICT, so it must be cleared first; worlds, jobs and schedules are then removed by
    // ON DELETE CASCADE, and backups and events keep their rows (ON DELETE SET NULL).
    // SET @Id = 1;
    public const string ClearLaunchWorld = """
        UPDATE instances
        SET launch_world_id = NULL
        WHERE id = @Id;
        """;

    // SET @Id = 1;
    public const string Delete = """
        DELETE FROM instances
        WHERE id = @Id;
        """;
}
