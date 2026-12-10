using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data;

namespace Planetarium.Data.Tests;

/// <summary>
/// The same tests run against every query mode and database, so the raw SQL and the
/// LINQ implementations must behave the same.
/// SQLite runs in memory, always. MySQL runs only when the environment variable
/// PLANETARIUM_TEST_MYSQL holds a server connection string (no database; the user needs
/// CREATE/DROP rights), e.g. "server=localhost;port=3306;user=root;password=...".
/// Each test gets its own throwaway database.
/// </summary>
public abstract class RepositoryTestBase : IAsyncLifetime
{
    public const string MySqlEnvironmentVariable = "PLANETARIUM_TEST_MYSQL";

    private readonly SqliteConnection? keepAlive;
    private readonly ServiceProvider services;
    private readonly DatabaseProvider provider;

    protected RepositoryTestBase(QueryMode queryMode, DatabaseProvider provider = DatabaseProvider.Sqlite)
    {
        this.provider = provider;
        string connectionString;

        if (provider == DatabaseProvider.MySql)
        {
            var server = Environment.GetEnvironmentVariable(MySqlEnvironmentVariable);
            Skip.If(string.IsNullOrWhiteSpace(server), $"Set {MySqlEnvironmentVariable} to run the MySQL tests.");
            connectionString = $"{server!.TrimEnd(';')};database=planetarium_test_{Guid.NewGuid():N}";
        }
        else
        {
            connectionString = $"Data Source=file:test-{Guid.NewGuid():N}?mode=memory&cache=shared";
            keepAlive = new SqliteConnection(connectionString);
            keepAlive.Open();
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Provider"] = provider.ToString(),
                ["Storage:QueryMode"] = queryMode.ToString(),
                [$"ConnectionStrings:{provider}"] = connectionString,
            })
            .Build();

        services = new ServiceCollection().AddPlanetariumData(configuration).BuildServiceProvider();
        Instances = services.GetRequiredService<IInstanceRepository>();
        Worlds = services.GetRequiredService<IWorldRepository>();
    }

    protected IInstanceRepository Instances { get; }

    protected IWorldRepository Worlds { get; }

    // Migrate also creates the MySQL test database.
    public async Task InitializeAsync() => await services.MigratePlanetariumDatabaseAsync();

    public async Task DisposeAsync()
    {
        if (provider == DatabaseProvider.MySql)
        {
            var factory = services.GetRequiredService<IDbContextFactory<PlanetariumDbContext>>();
            await using var db = await factory.CreateDbContextAsync();
            await db.Database.EnsureDeletedAsync();
        }

        await services.DisposeAsync();
        if (keepAlive is not null)
        {
            await keepAlive.DisposeAsync();
        }
    }


    protected static Instance NewInstance(string serviceName, string? name = null) => new()
    {
        Name = name ?? serviceName,
        ServiceName = serviceName,
        Hostname = $"{serviceName}.example.com",
        FoundryVersion = "14.371",
        Mode = InstanceMode.Dedicated,
    };

    protected static World NewWorld(int instanceId, string foundryId, DateTime? archivedUtc = null) => new()
    {
        InstanceId = instanceId,
        FoundryId = foundryId,
        Title = foundryId,
        ArchivedUtc = archivedUtc,
    };

    private static readonly DateTime SomeTime = new(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);

    [SkippableFact]
    public async Task Add_then_GetById_returns_the_instance()
    {
        var added = await Instances.AddAsync(NewInstance("frostmaiden", "Rime of the Frostmaiden"));

        var loaded = await Instances.GetByIdAsync(added.Id);

        Assert.NotNull(loaded);
        Assert.True(added.Id > 0);
        Assert.Equal("Rime of the Frostmaiden", loaded.Name);
        Assert.Equal("frostmaiden", loaded.ServiceName);
        Assert.Equal(InstanceMode.Dedicated, loaded.Mode);
    }

    [SkippableFact]
    public async Task GetAll_is_ordered_by_name()
    {
        await Instances.AddAsync(NewInstance("strahd", "Curse of Strahd"));
        await Instances.AddAsync(NewInstance("dev", "Dev"));
        await Instances.AddAsync(NewInstance("frostmaiden", "Rime of the Frostmaiden"));

        var all = await Instances.GetAllAsync();

        Assert.Equal(["Curse of Strahd", "Dev", "Rime of the Frostmaiden"], all.Select(i => i.Name));
    }

    [SkippableFact]
    public async Task GetByServiceName_finds_the_instance_or_returns_null()
    {
        await Instances.AddAsync(NewInstance("strahd"));

        Assert.NotNull(await Instances.GetByServiceNameAsync("strahd"));
        Assert.Null(await Instances.GetByServiceNameAsync("missing"));
    }

    [SkippableFact]
    public async Task Update_changes_the_stored_values()
    {
        var instance = await Instances.AddAsync(NewInstance("dev"));
        instance.FoundryVersion = "14.372";
        instance.Mode = InstanceMode.Rotating;

        Assert.True(await Instances.UpdateAsync(instance));

        var loaded = await Instances.GetByIdAsync(instance.Id);
        Assert.Equal("14.372", loaded!.FoundryVersion);
        Assert.Equal(InstanceMode.Rotating, loaded.Mode);
    }

    [SkippableFact]
    public async Task Update_and_Delete_return_false_for_unknown_id()
    {
        var ghost = NewInstance("ghost");
        ghost.Id = 999;

        Assert.False(await Instances.UpdateAsync(ghost));
        Assert.False(await Instances.DeleteAsync(999));
    }

    [SkippableFact]
    public async Task Delete_instance_also_deletes_its_worlds()
    {
        var instance = await Instances.AddAsync(NewInstance("strahd"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "curse-of-strahd"));

        Assert.True(await Instances.DeleteAsync(instance.Id));

        Assert.Null(await Instances.GetByIdAsync(instance.Id));
        Assert.Null(await Worlds.GetByIdAsync(world.Id));
    }

    [SkippableFact]
    public async Task Worlds_are_listed_existing_first_then_archived_each_by_title()
    {
        var instance = await Instances.AddAsync(NewInstance("rotating"));
        await Worlds.AddAsync(NewWorld(instance.Id, "b-world"));
        await Worlds.AddAsync(NewWorld(instance.Id, "a-archived", archivedUtc: SomeTime));
        await Worlds.AddAsync(NewWorld(instance.Id, "c-world"));
        await Worlds.AddAsync(NewWorld(instance.Id, "a-world"));

        var worlds = await Worlds.GetByInstanceAsync(instance.Id);

        Assert.Equal(["a-world", "b-world", "c-world", "a-archived"], worlds.Select(w => w.FoundryId));
    }

    [SkippableFact]
    public async Task World_update_renames_and_archives_then_delete()
    {
        var instance = await Instances.AddAsync(NewInstance("dev"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "test-world"));
        world.Title = "Renamed";
        world.ArchivedUtc = SomeTime;

        Assert.True(await Worlds.UpdateAsync(world));
        var loaded = await Worlds.GetByIdAsync(world.Id);
        Assert.Equal("Renamed", loaded!.Title);
        Assert.Equal(SomeTime, loaded.ArchivedUtc);

        Assert.True(await Worlds.DeleteAsync(world.Id));
        Assert.Null(await Worlds.GetByIdAsync(world.Id));
        Assert.False(await Worlds.DeleteAsync(world.Id));
    }

    [SkippableFact]
    public async Task Launch_world_can_be_one_of_the_instances_own_worlds()
    {
        var instance = await Instances.AddAsync(NewInstance("frostmaiden"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "rime-of-the-frostmaiden"));
        instance.LaunchWorldId = world.Id;

        Assert.True(await Instances.UpdateAsync(instance));

        Assert.Equal(world.Id, (await Instances.GetByIdAsync(instance.Id))!.LaunchWorldId);
    }

    [SkippableFact]
    public async Task Launch_world_of_another_instance_is_rejected_by_the_database()
    {
        var strahd = await Instances.AddAsync(NewInstance("strahd"));
        var frostmaiden = await Instances.AddAsync(NewInstance("frostmaiden"));
        var frostWorld = await Worlds.AddAsync(NewWorld(frostmaiden.Id, "rime-of-the-frostmaiden"));
        strahd.LaunchWorldId = frostWorld.Id;

        await Assert.ThrowsAnyAsync<Exception>(() => Instances.UpdateAsync(strahd));

        Assert.Null((await Instances.GetByIdAsync(strahd.Id))!.LaunchWorldId);
    }

    [SkippableFact]
    public async Task Delete_instance_with_a_launch_world_deletes_it_and_its_worlds()
    {
        var instance = await Instances.AddAsync(NewInstance("strahd"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "curse-of-strahd"));
        instance.LaunchWorldId = world.Id;
        await Instances.UpdateAsync(instance);

        Assert.True(await Instances.DeleteAsync(instance.Id));

        Assert.Null(await Instances.GetByIdAsync(instance.Id));
        Assert.Null(await Worlds.GetByIdAsync(world.Id));
    }

    [SkippableFact]
    public async Task Delete_launch_world_clears_it_on_the_instance()
    {
        var instance = await Instances.AddAsync(NewInstance("strahd"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "curse-of-strahd"));
        instance.LaunchWorldId = world.Id;
        await Instances.UpdateAsync(instance);

        Assert.True(await Worlds.DeleteAsync(world.Id));

        Assert.Null((await Instances.GetByIdAsync(instance.Id))!.LaunchWorldId);
    }
}

public sealed class RawSqlRepositoryTests() : RepositoryTestBase(QueryMode.RawSql);

public sealed class LinqRepositoryTests() : RepositoryTestBase(QueryMode.Linq);

public sealed class MySqlRawSqlRepositoryTests() : RepositoryTestBase(QueryMode.RawSql, DatabaseProvider.MySql);

public sealed class MySqlLinqRepositoryTests() : RepositoryTestBase(QueryMode.Linq, DatabaseProvider.MySql);
