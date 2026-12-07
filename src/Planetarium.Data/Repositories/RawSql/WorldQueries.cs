namespace Planetarium.Data.Repositories.RawSql;

/// <summary>
/// SQL used by <see cref="RawSqlWorldRepository"/>.
/// Each query can be copied into MySQL Workbench / DBeaver as-is: run the SET lines
/// in the comment above it first to give the @parameters a value.
/// The same SQL also runs on SQLite.
/// </summary>
public static class WorldQueries
{
    // SET @InstanceId = 1;
    public const string GetByInstance = """
        SELECT id, instance_id, foundry_id, title, game_system, is_active, last_played_utc
        FROM worlds
        WHERE instance_id = @InstanceId
        ORDER BY is_active DESC, title;
        """;

    // SET @Id = 1;
    public const string GetById = """
        SELECT id, instance_id, foundry_id, title, game_system, is_active, last_played_utc
        FROM worlds
        WHERE id = @Id;
        """;

    // SET @InstanceId = 1;
    // SET @FoundryId = 'rime-of-the-frostmaiden';
    // SET @Title = 'Rime of the Frostmaiden';
    // SET @GameSystem = 'dnd5e';
    // SET @IsActive = 1;
    // SET @LastPlayedUtc = NULL;
    public const string Insert = """
        INSERT INTO worlds (instance_id, foundry_id, title, game_system, is_active, last_played_utc)
        VALUES (@InstanceId, @FoundryId, @Title, @GameSystem, @IsActive, @LastPlayedUtc);
        """;

    // SET @Id = 1;
    // SET @FoundryId = 'rime-of-the-frostmaiden';
    // SET @Title = 'Rime of the Frostmaiden';
    // SET @GameSystem = 'dnd5e';
    // SET @IsActive = 1;
    // SET @LastPlayedUtc = UTC_TIMESTAMP();
    public const string Update = """
        UPDATE worlds
        SET foundry_id = @FoundryId,
            title = @Title,
            game_system = @GameSystem,
            is_active = @IsActive,
            last_played_utc = @LastPlayedUtc
        WHERE id = @Id;
        """;

    // SET @Id = 1;
    public const string Delete = """
        DELETE FROM worlds
        WHERE id = @Id;
        """;

    // Step 1 of "set active world": find the world's instance.
    // SET @WorldId = 2;
    public const string GetInstanceIdOfWorld = """
        SELECT instance_id
        FROM worlds
        WHERE id = @WorldId;
        """;

    // Step 2: mark that world active and every other world of the instance inactive.
    // SET @InstanceId = 1;
    // SET @WorldId = 2;
    public const string SetActive = """
        UPDATE worlds
        SET is_active = CASE WHEN id = @WorldId THEN 1 ELSE 0 END
        WHERE instance_id = @InstanceId;
        """;
}
