using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data;

namespace Planetarium.Data.Tests;

/// <summary>
/// The same tests run against both query modes on an in-memory SQLite database,
/// so the raw SQL and the LINQ implementations must behave the same.
/// </summary>
public abstract class RepositoryTestBase : IAsyncLifetime
{
    private readonly SqliteConnection keepAlive;
    private readonly ServiceProvider services;

    protected RepositoryTestBase(QueryMode queryMode)
    {
        var connectionString = $"Data Source=file:test-{Guid.NewGuid():N}?mode=memory&cache=shared";
        keepAlive = new SqliteConnection(connectionString);
        keepAlive.Open();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Provider"] = "Sqlite",
                ["Storage:QueryMode"] = queryMode.ToString(),
                ["ConnectionStrings:Sqlite"] = connectionString,
            })
            .Build();

        services = new ServiceCollection().AddPlanetariumData(configuration).BuildServiceProvider();
        Instances = services.GetRequiredService<IInstanceRepository>();
        Worlds = services.GetRequiredService<IWorldRepository>();
    }

    protected IInstanceRepository Instances { get; }

    protected IWorldRepository Worlds { get; }

    public async Task InitializeAsync() => await services.MigratePlanetariumDatabaseAsync();

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await keepAlive.DisposeAsync();
    }

    protected static Instance NewInstance(string serviceName, string? name = null) => new()
    {
        Name = name ?? serviceName,
        ServiceName = serviceName,
        Hostname = $"{serviceName}.example.com",
        FoundryVersion = "13.348",
        Mode = InstanceMode.Dedicated,
    };

    protected static World NewWorld(int instanceId, string foundryId, bool isActive = false) => new()
    {
        InstanceId = instanceId,
        FoundryId = foundryId,
        Title = foundryId,
        GameSystem = "dnd5e",
        IsActive = isActive,
    };

    [Fact]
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

    [Fact]
    public async Task GetAll_is_ordered_by_name()
    {
        await Instances.AddAsync(NewInstance("strahd", "Curse of Strahd"));
        await Instances.AddAsync(NewInstance("dev", "Dev"));
        await Instances.AddAsync(NewInstance("frostmaiden", "Rime of the Frostmaiden"));

        var all = await Instances.GetAllAsync();

        Assert.Equal(["Curse of Strahd", "Dev", "Rime of the Frostmaiden"], all.Select(i => i.Name));
    }

    [Fact]
    public async Task GetByServiceName_finds_the_instance_or_returns_null()
    {
        await Instances.AddAsync(NewInstance("strahd"));

        Assert.NotNull(await Instances.GetByServiceNameAsync("strahd"));
        Assert.Null(await Instances.GetByServiceNameAsync("missing"));
    }

    [Fact]
    public async Task Update_changes_the_stored_values()
    {
        var instance = await Instances.AddAsync(NewInstance("dev"));
        instance.FoundryVersion = "13.351";
        instance.Mode = InstanceMode.Rotating;

        Assert.True(await Instances.UpdateAsync(instance));

        var loaded = await Instances.GetByIdAsync(instance.Id);
        Assert.Equal("13.351", loaded!.FoundryVersion);
        Assert.Equal(InstanceMode.Rotating, loaded.Mode);
    }

    [Fact]
    public async Task Update_and_Delete_return_false_for_unknown_id()
    {
        var ghost = NewInstance("ghost");
        ghost.Id = 999;

        Assert.False(await Instances.UpdateAsync(ghost));
        Assert.False(await Instances.DeleteAsync(999));
    }

    [Fact]
    public async Task Delete_instance_also_deletes_its_worlds()
    {
        var instance = await Instances.AddAsync(NewInstance("strahd"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "curse-of-strahd"));

        Assert.True(await Instances.DeleteAsync(instance.Id));

        Assert.Null(await Instances.GetByIdAsync(instance.Id));
        Assert.Null(await Worlds.GetByIdAsync(world.Id));
    }

    [Fact]
    public async Task Worlds_are_listed_active_first_then_by_title()
    {
        var instance = await Instances.AddAsync(NewInstance("rotating"));
        await Worlds.AddAsync(NewWorld(instance.Id, "b-world"));
        await Worlds.AddAsync(NewWorld(instance.Id, "c-world", isActive: true));
        await Worlds.AddAsync(NewWorld(instance.Id, "a-world"));

        var worlds = await Worlds.GetByInstanceAsync(instance.Id);

        Assert.Equal(["c-world", "a-world", "b-world"], worlds.Select(w => w.FoundryId));
    }

    [Fact]
    public async Task SetActive_makes_exactly_one_world_active()
    {
        var instance = await Instances.AddAsync(NewInstance("rotating"));
        var first = await Worlds.AddAsync(NewWorld(instance.Id, "first", isActive: true));
        var second = await Worlds.AddAsync(NewWorld(instance.Id, "second"));

        Assert.True(await Worlds.SetActiveAsync(second.Id));

        Assert.False((await Worlds.GetByIdAsync(first.Id))!.IsActive);
        Assert.True((await Worlds.GetByIdAsync(second.Id))!.IsActive);
        Assert.False(await Worlds.SetActiveAsync(999));
    }

    [Fact]
    public async Task World_update_and_delete()
    {
        var instance = await Instances.AddAsync(NewInstance("dev"));
        var world = await Worlds.AddAsync(NewWorld(instance.Id, "test-world"));
        world.Title = "Renamed";
        world.LastPlayedUtc = new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);

        Assert.True(await Worlds.UpdateAsync(world));
        var loaded = await Worlds.GetByIdAsync(world.Id);
        Assert.Equal("Renamed", loaded!.Title);
        Assert.Equal(world.LastPlayedUtc, loaded.LastPlayedUtc);

        Assert.True(await Worlds.DeleteAsync(world.Id));
        Assert.Null(await Worlds.GetByIdAsync(world.Id));
    }
}

public sealed class RawSqlRepositoryTests() : RepositoryTestBase(QueryMode.RawSql);

public sealed class LinqRepositoryTests() : RepositoryTestBase(QueryMode.Linq);
