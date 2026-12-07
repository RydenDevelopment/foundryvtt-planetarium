namespace Planetarium.Data.Repositories.RawSql;

/// <summary>
/// SQL used by <see cref="RawSqlInstanceRepository"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public static class InstanceQueries
{
    public const string GetAll = """
        SELECT id, name, service_name, hostname, foundry_version, mode, created_utc
        FROM instances
        ORDER BY name;
        """;

    // SET @Id = 1;
    public const string GetById = """
        SELECT id, name, service_name, hostname, foundry_version, mode, created_utc
        FROM instances
        WHERE id = @Id;
        """;

    // SET @ServiceName = 'frostmaiden';
    public const string GetByServiceName = """
        SELECT id, name, service_name, hostname, foundry_version, mode, created_utc
        FROM instances
        WHERE service_name = @ServiceName;
        """;

    // SET @Name = 'Rime of the Frostmaiden';
    // SET @ServiceName = 'frostmaiden';
    // SET @Hostname = 'frostmaiden.example.com';
    // SET @FoundryVersion = '13.348';
    // SET @Mode = 'Dedicated';
    // SET @CreatedUtc = UTC_TIMESTAMP();
    public const string Insert = """
        INSERT INTO instances (name, service_name, hostname, foundry_version, mode, created_utc)
        VALUES (@Name, @ServiceName, @Hostname, @FoundryVersion, @Mode, @CreatedUtc);
        """;

    // SET @Id = 1;
    // SET @Name = 'Rime of the Frostmaiden';
    // SET @ServiceName = 'frostmaiden';
    // SET @Hostname = 'frostmaiden.example.com';
    // SET @FoundryVersion = '13.351';
    // SET @Mode = 'Dedicated';
    public const string Update = """
        UPDATE instances
        SET name = @Name,
            service_name = @ServiceName,
            hostname = @Hostname,
            foundry_version = @FoundryVersion,
            mode = @Mode
        WHERE id = @Id;
        """;

    // Run DeleteWorlds and Delete together in one transaction.
    // SET @Id = 1;
    public const string DeleteWorlds = """
        DELETE FROM worlds
        WHERE instance_id = @Id;
        """;

    // SET @Id = 1;
    public const string Delete = """
        DELETE FROM instances
        WHERE id = @Id;
        """;
}
