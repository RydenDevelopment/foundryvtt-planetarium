using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Data;

namespace Planetarium.Data.Tests;

/// <summary>
/// The same tests run against every query mode and database, so the hand-written SQL and the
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
        Licences = services.GetRequiredService<IRepository<Licence, int>>();
        Secrets = services.GetRequiredService<IRepository<Secret, string>>();
        Settings = services.GetRequiredService<IRepository<Setting, string>>();
        Demo = services.GetRequiredService<Planetarium.Data.Demo.DemoData>();
        Reports = services.GetRequiredService<IReportRepository>();
        Events = services.GetRequiredService<IEventRepository>();
        Vault = services.GetRequiredService<IVaultRepository>();
        BackupsRepository = services.GetRequiredService<IBackupRepository>();
        SecretValues = services.GetRequiredService<Planetarium.Data.Security.SecretStore>();
    }

    protected IInstanceRepository Instances { get; }

    protected IWorldRepository Worlds { get; }

    protected IRepository<Licence, int> Licences { get; }

    protected IRepository<Secret, string> Secrets { get; }

    protected IRepository<Setting, string> Settings { get; }

    protected Planetarium.Data.Demo.DemoData Demo { get; }

    protected IReportRepository Reports { get; }

    protected IEventRepository Events { get; }

    protected IVaultRepository Vault { get; }

    protected IBackupRepository BackupsRepository { get; }

    protected Planetarium.Data.Security.SecretStore SecretValues { get; }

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
    public async Task GetPage_returns_one_page_sorted_by_name_with_the_total()
    {
        foreach (var name in new[] { "Echo", "Alpha", "Delta", "Bravo", "Charlie" })
        {
            await Instances.AddAsync(NewInstance(name.ToLowerInvariant(), name));
        }

        var page = await Instances.GetPageAsync(page: 2, pageSize: 2);

        Assert.Equal(["Charlie", "Delta"], page.Items.Select(i => i.Name));
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(3, page.PageCount);
        Assert.True(page.HasPrevious);
        Assert.True(page.HasNext);
    }

    [SkippableFact]
    public async Task GetPage_clamps_page_and_page_size()
    {
        await Instances.AddAsync(NewInstance("dev"));

        var first = await Instances.GetPageAsync(page: 0, pageSize: 0);
        var huge = await Instances.GetPageAsync(pageSize: 100_000);
        var past = await Instances.GetPageAsync(page: 9);

        Assert.Equal((1, Paging.DefaultPageSize), (first.Page, first.PageSize));
        Assert.Single(first.Items);
        Assert.Equal(Paging.MaxPageSize, huge.PageSize);
        Assert.Empty(past.Items);
        Assert.Equal(1, past.TotalCount);
    }

    [SkippableFact]
    public async Task Update_never_changes_created_utc()
    {
        var instance = await Instances.AddAsync(NewInstance("dev"));
        var created = (await Instances.GetByIdAsync(instance.Id))!.CreatedUtc;
        var changed = NewInstance("dev", "Renamed");
        changed.Id = instance.Id; // CreatedUtc left empty on purpose

        Assert.True(await Instances.UpdateAsync(changed));

        var loaded = await Instances.GetByIdAsync(instance.Id);
        Assert.Equal("Renamed", loaded!.Name);
        Assert.Equal(created, loaded.CreatedUtc);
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

    [SkippableFact]
    public async Task Secrets_use_their_name_as_key()
    {
        var secret = await Secrets.AddAsync(new Secret { Name = "licence/main/key", ValueEncrypted = "v1" });
        Assert.NotEqual(default, secret.UpdatedUtc);

        var loaded = await Secrets.GetByIdAsync("licence/main/key");
        Assert.Equal("v1", loaded!.ValueEncrypted);

        loaded.ValueEncrypted = "v2";
        Assert.True(await Secrets.UpdateAsync(loaded));
        Assert.Equal("v2", (await Secrets.GetByIdAsync("licence/main/key"))!.ValueEncrypted);

        Assert.True(await Secrets.DeleteAsync("licence/main/key"));
        Assert.Null(await Secrets.GetByIdAsync("licence/main/key"));
        Assert.False(await Secrets.DeleteAsync("licence/main/key"));
    }

    [SkippableFact]
    public async Task Licences_use_the_generic_repository_end_to_end()
    {
        await Secrets.AddAsync(new Secret { Name = "licence/b/key", ValueEncrypted = "x" });
        await Secrets.AddAsync(new Secret { Name = "licence/a/key", ValueEncrypted = "y" });
        var b = await Licences.AddAsync(new Licence { Label = "Second", KeySecret = "licence/b/key" });
        var a = await Licences.AddAsync(new Licence { Label = "Main", KeySecret = "licence/a/key" });

        Assert.True(a.Id > 0);
        Assert.NotEqual(default, a.CreatedUtc);
        Assert.Equal(["Second", "Main"], (await Licences.GetPageAsync()).Items.Select(l => l.Label)); // by key

        b.Label = "Spare";
        Assert.True(await Licences.UpdateAsync(b));
        Assert.Equal("Spare", (await Licences.GetByIdAsync(b.Id))!.Label);

        Assert.True(await Licences.DeleteAsync(b.Id));
        Assert.Null(await Licences.GetByIdAsync(b.Id));
    }

    [SkippableFact]
    public async Task A_licence_or_secret_in_use_cannot_be_deleted()
    {
        await Secrets.AddAsync(new Secret { Name = "licence/main/key", ValueEncrypted = "x" });
        var licence = await Licences.AddAsync(new Licence { Label = "Main", KeySecret = "licence/main/key" });
        var instance = await Instances.AddAsync(NewInstance("frostmaiden"));
        instance.LicenceId = licence.Id;
        await Instances.UpdateAsync(instance);

        // ON DELETE RESTRICT: the database refuses both.
        await Assert.ThrowsAnyAsync<Exception>(() => Licences.DeleteAsync(licence.Id));
        await Assert.ThrowsAnyAsync<Exception>(() => Secrets.DeleteAsync("licence/main/key"));

        // Deleting the instance never deletes its licence.
        await Instances.DeleteAsync(instance.Id);
        Assert.NotNull(await Licences.GetByIdAsync(licence.Id));
    }

    [SkippableFact]
    public async Task Search_joins_licence_and_launch_world_and_counts_worlds()
    {
        await Secrets.AddAsync(new Secret { Name = "licence/main/key", ValueEncrypted = "x" });
        var licence = await Licences.AddAsync(new Licence { Label = "Main", KeySecret = "licence/main/key" });
        var frost = await Instances.AddAsync(NewInstance("frostmaiden", "Rime of the Frostmaiden"));
        await Instances.AddAsync(NewInstance("strahd", "Curse of Strahd"));
        var rime = await Worlds.AddAsync(NewWorld(frost.Id, "rime"));
        await Worlds.AddAsync(NewWorld(frost.Id, "side-quest"));
        await Worlds.AddAsync(NewWorld(frost.Id, "old", archivedUtc: SomeTime));
        frost.LicenceId = licence.Id;
        frost.LaunchWorldId = rime.Id;
        await Instances.UpdateAsync(frost);

        var result = await Instances.SearchAsync(new InstanceSearch());

        Assert.Equal(2, result.TotalCount);
        var strahd = result.Items[0];
        Assert.Equal(("Curse of Strahd", null, null, 0), (strahd.Name, strahd.LicenceLabel, strahd.LaunchWorldTitle, strahd.WorldCount));
        var row = result.Items[1];
        Assert.Equal(("Main", "rime", 2), (row.LicenceLabel, row.LaunchWorldTitle, row.WorldCount)); // archived not counted
        Assert.Equal("frostmaiden.example.com", row.Hostname);
    }

    [SkippableFact]
    public async Task Search_matches_name_service_name_or_hostname_ignoring_case()
    {
        await Instances.AddAsync(NewInstance("frostmaiden", "Rime of the Frostmaiden"));
        await Instances.AddAsync(NewInstance("strahd", "Curse of Strahd"));
        var hosted = NewInstance("dev", "Test bench");
        hosted.Hostname = "sandbox.example.com";
        await Instances.AddAsync(hosted);

        async Task<string[]> Find(string text) =>
            (await Instances.SearchAsync(new InstanceSearch(text))).Items.Select(i => i.ServiceName).ToArray();

        Assert.Equal(["frostmaiden"], await Find("FROST"));
        Assert.Equal(["strahd"], await Find("curse"));
        Assert.Equal(["dev"], await Find("sandbox"));
        Assert.Equal(3, (await Find("  ")).Length);
        Assert.Empty(await Find("nothing"));
    }

    [SkippableFact]
    public async Task Search_treats_wildcards_and_quotes_as_plain_text()
    {
        await Instances.AddAsync(NewInstance("plain", "Plain"));
        await Instances.AddAsync(NewInstance("percent", "100% Fun"));
        await Instances.AddAsync(NewInstance("under", "A_B"));
        await Instances.AddAsync(NewInstance("quote", "Dragon's Lair"));

        async Task<string[]> Find(string text) =>
            (await Instances.SearchAsync(new InstanceSearch(text))).Items.Select(i => i.ServiceName).ToArray();

        Assert.Equal(["percent"], await Find("%"));
        Assert.Equal(["under"], await Find("_"));
        Assert.Equal(["quote"], await Find("'"));
        // SQL injection attempts are only text to search for: nothing matches, nothing runs.
        Assert.Empty(await Find("'; DROP TABLE instances; --"));
        Assert.Empty(await Find("' OR '1'='1"));
        Assert.Empty(await Find("%' OR 1=1 --"));
        Assert.Equal(4, (await Instances.SearchAsync(new InstanceSearch())).TotalCount); // table still there
    }

    [SkippableFact]
    public async Task Injection_attempts_are_stored_and_found_as_plain_text()
    {
        const string attack = "Robert'); DROP TABLE instances; --";
        var added = await Instances.AddAsync(NewInstance("bobby", attack));
        await Instances.AddAsync(NewInstance("other", "Other"));

        var loaded = await Instances.GetByIdAsync(added.Id);
        Assert.Equal(attack, loaded!.Name);

        loaded.Name = "x' WHERE 1=1; UPDATE instances SET name = 'hacked";
        Assert.True(await Instances.UpdateAsync(loaded));

        var all = await Instances.SearchAsync(new InstanceSearch());
        Assert.Equal(2, all.TotalCount);
        Assert.Equal(["Other", "x' WHERE 1=1; UPDATE instances SET name = 'hacked"],
            all.Items.Select(i => i.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(["bobby"], (await Instances.SearchAsync(new InstanceSearch("1=1; UPDATE"))).Items.Select(i => i.ServiceName));
    }

    [SkippableFact]
    public async Task Search_sorts_by_the_chosen_column_and_pages()
    {
        foreach (var (service, name, version) in new[] { ("b", "Bravo", "14.360"), ("a", "Alpha", "14.371"), ("c", "Charlie", "13.348") })
        {
            var instance = NewInstance(service, name);
            instance.FoundryVersion = version;
            await Instances.AddAsync(instance);
        }

        async Task<string[]> Names(InstanceSort sort, bool descending, int page = 1, int pageSize = 50) =>
            (await Instances.SearchAsync(new InstanceSearch(null, sort, descending, page, pageSize))).Items.Select(i => i.Name).ToArray();

        Assert.Equal(["Alpha", "Bravo", "Charlie"], await Names(InstanceSort.Name, false));
        Assert.Equal(["Charlie", "Bravo", "Alpha"], await Names(InstanceSort.Name, true));
        Assert.Equal(["Charlie", "Bravo", "Alpha"], await Names(InstanceSort.FoundryVersion, false));
        Assert.Equal(["Alpha", "Bravo", "Charlie"], await Names(InstanceSort.FoundryVersion, true));
        Assert.Equal(["Bravo"], await Names(InstanceSort.Name, false, page: 2, pageSize: 1));

        var last = await Instances.SearchAsync(new InstanceSearch(null, InstanceSort.Name, false, 2, 2));
        Assert.Equal((3, 2, false), (last.TotalCount, last.PageCount, last.HasNext));
    }

    [SkippableFact]
    public async Task Archiving_moves_a_system_to_the_archived_list_and_back()
    {
        var frost = await Instances.AddAsync(NewInstance("frostmaiden", "Rime of the Frostmaiden"));
        await Instances.AddAsync(NewInstance("strahd", "Curse of Strahd"));

        frost.ArchivedUtc = SomeTime;
        Assert.True(await Instances.UpdateAsync(frost));

        var inUse = await Instances.SearchAsync(new InstanceSearch());
        var archived = await Instances.SearchAsync(new InstanceSearch(Archived: true));
        Assert.Equal(["strahd"], inUse.Items.Select(i => i.ServiceName));
        Assert.Equal((1, 1), (inUse.TotalCount, archived.TotalCount));
        Assert.Equal(("frostmaiden", SomeTime), (archived.Items[0].ServiceName, archived.Items[0].ArchivedUtc));
        Assert.Equal("Rime of the Frostmaiden", (await Instances.GetByIdAsync(frost.Id))!.Name); // kept as it was

        frost.ArchivedUtc = null;
        await Instances.UpdateAsync(frost);
        Assert.Equal(2, (await Instances.SearchAsync(new InstanceSearch())).TotalCount);
        Assert.Empty((await Instances.SearchAsync(new InstanceSearch(Archived: true))).Items);
    }

    [SkippableFact]
    public async Task Demo_data_loads_next_to_real_data_and_removes_only_itself()
    {
        var before = await Instances.AddAsync(NewInstance("real-before", "Real before"));

        await Demo.LoadAsync();
        var after = await Instances.AddAsync(NewInstance("real-after", "Real after"));

        Assert.NotNull(await Settings.GetByIdAsync(Planetarium.Data.Demo.DemoData.MarkerSetting));
        Assert.Equal("Curse of Strahd", (await Instances.GetByIdAsync(1002))!.Name);
        Assert.Equal(2, (await Worlds.GetByInstanceAsync(1002)).Count);
        var inUse = await Instances.SearchAsync(new InstanceSearch(PageSize: Paging.MaxPageSize));
        Assert.Equal(7, inUse.TotalCount); // five demo systems in use, two real ones
        Assert.True(after.Id > 1006);

        // A second load hits the same keys, fails and is rolled back as a whole.
        await Assert.ThrowsAnyAsync<Exception>(() => Demo.LoadAsync());
        Assert.Equal(7, (await Instances.SearchAsync(new InstanceSearch(PageSize: Paging.MaxPageSize))).TotalCount);
        Assert.Equal(1, (await Instances.SearchAsync(new InstanceSearch(PageSize: Paging.MaxPageSize, Archived: true))).TotalCount);

        await Demo.RemoveAsync();

        var left = (await Instances.SearchAsync(new InstanceSearch(PageSize: Paging.MaxPageSize))).Items.Select(i => i.ServiceName);
        Assert.Equal(["real-after", "real-before"], left.Order());
        Assert.Null(await Settings.GetByIdAsync(Planetarium.Data.Demo.DemoData.MarkerSetting));
        Assert.Null(await Secrets.GetByIdAsync("demo/licence/main"));
        Assert.NotNull(await Instances.GetByIdAsync(before.Id));
    }

    [SkippableFact]
    public async Task Reports_are_empty_without_data()
    {
        Assert.Empty(await Reports.BackupsPerSystemAsync());
        Assert.Empty(await Reports.EventsPerSystemAsync());
    }

    [SkippableFact]
    public async Task Backups_per_system_groups_the_backup_overview_view()
    {
        await Demo.LoadAsync();

        var rows = await Reports.BackupsPerSystemAsync();

        // Largest total first; the deleted system groups under the name its backup was made under.
        Assert.Equal(
            ["Kingmaker", "Curse of Strahd", "Rime of the Frostmaiden", "Tomb of Annihilation",
             "Waterdeep: Dragon Heist", "One-shots", "Storm King's Thunder"],
            rows.Select(r => r.SystemName));
        Assert.Equal(new BackupsPerSystem(1002, "Curse of Strahd", 15, 1, 22_520_189_006, 1_501_345_934,
            new DateTime(2026, 12, 8, 4, 1, 50, DateTimeKind.Utc), 1, 1), rows[1]);
        Assert.Equal(new BackupsPerSystem(null, "Storm King's Thunder", 1, 0, 566_243_385, 566_243_385,
            new DateTime(2026, 9, 3, 22, 3, 0, DateTimeKind.Utc), 0, 0), rows[6]);
        Assert.Equal(77, rows.Sum(r => r.Backups));
    }

    [SkippableFact]
    public async Task Events_per_system_counts_severities_and_failed_alerts()
    {
        await Demo.LoadAsync();

        var rows = await Reports.EventsPerSystemAsync();

        // Most errors first, then most warnings, then by name (NULL, Planetarium itself, sorts first).
        Assert.Equal(
            ["Kingmaker", "Curse of Strahd", null, "One-shots", "Rime of the Frostmaiden",
             "Tomb of Annihilation", "Waterdeep: Dragon Heist"],
            rows.Select(r => r.SystemName));
        Assert.Equal(new EventsPerSystem(1004, "Kingmaker", 3, 2, 0, 1,
            new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc), 0), rows[0]);
        Assert.Equal(new EventsPerSystem(1002, "Curse of Strahd", 3, 1, 2, 0,
            new DateTime(2026, 11, 10, 4, 25, 0, DateTimeKind.Utc), 1), rows[1]);
        Assert.Equal(12, rows.Sum(r => r.Events));
    }

    [SkippableFact]
    public async Task Event_log_pages_newest_first_with_system_names()
    {
        Assert.Equal(0, (await Events.GetLatestAsync(1, 5)).TotalCount);
        await Demo.LoadAsync();

        var first = await Events.GetLatestAsync(1, 5);
        var last = await Events.GetLatestAsync(3, 5);

        Assert.Equal((12, 3), (first.TotalCount, first.PageCount));
        Assert.Equal([1012, 1011, 1010, 1009, 1008], first.Items.Select(e => e.Id));
        Assert.Equal(new EventEntry(1010, new DateTime(2026, 11, 19, 4, 1, 0, DateTimeKind.Utc), EventSeverity.Error,
            "BackupFailed", "Backup of Kingmaker failed: not enough free space on the NAS.", 1004, "Kingmaker"), first.Items[2]);
        Assert.Null(first.Items[0].SystemName); // about Planetarium itself
        Assert.Equal([1002, 1001], last.Items.Select(e => e.Id));
    }

    [SkippableFact]
    public async Task Vault_lists_licences_with_the_systems_that_use_them()
    {
        Assert.Equal(0, (await Vault.GetLicencesAsync(1, 10)).TotalCount);
        await Demo.LoadAsync();

        var all = await Vault.GetLicencesAsync(1, 10);
        var second = await Vault.GetLicencesAsync(2, 1);

        Assert.Equal(["Main licence", "Spare licence"], all.Items.Select(l => l.Label));
        var main = all.Items[0];
        Assert.Equal(("demo/licence/main", new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc)), (main.KeySecret, main.KeyUpdatedUtc));
        Assert.Equal(["Curse of Strahd", "Rime of the Frostmaiden"], main.Systems.Select(s => s.Name));
        Assert.True(main.IsShared);

        // Page 2 of 1 per page: only the spare licence, with only its own systems.
        Assert.Equal((2, 2), (second.TotalCount, second.PageCount));
        Assert.Equal("Spare licence", Assert.Single(second.Items).Label);
        Assert.Equal(["One-shots", "Waterdeep: Dragon Heist"], second.Items[0].Systems.Select(s => s.Name));
    }

    [SkippableFact]
    public async Task Vault_lists_secrets_with_what_uses_them()
    {
        await Demo.LoadAsync();
        await Secrets.AddAsync(new Secret { Name = "demo/unused", ValueEncrypted = "x" });

        var page = await Vault.GetSecretsAsync(1, 50);

        Assert.Equal(8, page.TotalCount);
        Assert.Equal(
            new (string, SecretUse?, string?)[]
            {
                ("demo/admin/frostmaiden", SecretUse.AdminKey, "Rime of the Frostmaiden"),
                ("demo/admin/strahd", SecretUse.AdminKey, "Curse of Strahd"),
                ("demo/licence/main", SecretUse.LicenceKey, "Main licence"),
                ("demo/licence/spare", SecretUse.LicenceKey, "Spare licence"),
                ("demo/notify/discord", SecretUse.NotificationTarget, "Discord #gm-alerts"),
                ("demo/notify/ntfy", SecretUse.NotificationTarget, "Phone (ntfy)"),
                ("demo/rclone/backblaze", SecretUse.DestinationCredentials, "Backblaze B2"),
                ("demo/unused", null, null),
            },
            page.Items.Select(s => (s.Name, s.Use, s.UsedBy)));
    }

    [SkippableFact]
    public async Task Backup_history_pages_newest_first_and_filters_by_system()
    {
        Assert.Equal(0, (await BackupsRepository.GetHistoryAsync(null, 1, 10)).TotalCount);
        await Demo.LoadAsync();

        var newest = await BackupsRepository.GetHistoryAsync(null, 1, 3);
        var strahd = await BackupsRepository.GetHistoryAsync("Curse of Strahd", 1, 50);
        var deleted = await BackupsRepository.GetHistoryAsync("Storm King's Thunder", 1, 50);

        Assert.Equal(77, newest.TotalCount);
        Assert.Equal([1076, 1075, 1074], newest.Items.Select(b => b.BackupId));
        Assert.Equal(("Kingmaker", JobStatus.Succeeded, 1L), (newest.Items[0].InstanceName, newest.Items[0].JobStatus, newest.Items[0].Copies));
        Assert.Equal(15, strahd.TotalCount);
        Assert.All(strahd.Items, b => Assert.Equal(1002, b.InstanceId));

        // A deleted system's backup keeps the name it was made under.
        var kept = Assert.Single(deleted.Items);
        Assert.Equal((1077, (int?)null, "Kept after the system was deleted"), (kept.BackupId, kept.InstanceId, kept.Notes));
    }

    [SkippableFact]
    public async Task Backup_history_lists_each_system_name_once()
    {
        await Demo.LoadAsync();

        Assert.Equal(
            ["Curse of Strahd", "Kingmaker", "One-shots", "Rime of the Frostmaiden", "Storm King's Thunder",
             "Tomb of Annihilation", "Waterdeep: Dragon Heist"],
            await BackupsRepository.GetHistorySystemsAsync());
    }

    [SkippableFact]
    public async Task Backup_schedules_list_their_world_and_destinations()
    {
        await Demo.LoadAsync();

        var all = await BackupsRepository.GetSchedulesAsync(1, 10);
        var second = await BackupsRepository.GetSchedulesAsync(2, 2);

        Assert.Equal(6, all.TotalCount);
        Assert.Equal(
            ["Curse of Strahd", "Kingmaker", "One-shots", "Rime of the Frostmaiden", "Tomb of Annihilation", "Waterdeep: Dragon Heist"],
            all.Items.Select(s => s.SystemName));
        Assert.Equal(["Backblaze B2", "NAS"], all.Items[0].Destinations);
        var oneShots = all.Items[2];
        Assert.Equal(new ScheduleSummary(1005, 1005, "One-shots", false, "Lost Mine of Phandelver", "0 5 * * 6", 3, 2, 1, true,
            new DateTime(2026, 12, 5, 5, 0, 0, DateTimeKind.Utc), oneShots.Destinations), oneShots);
        Assert.Equal(["NAS"], oneShots.Destinations);
        var tomb = all.Items[4];
        Assert.Equal((true, false, (string?)null), (tomb.SystemArchived, tomb.IsEnabled, tomb.WorldTitle));

        // Page 2 of 2 per page: only those schedules' destinations.
        Assert.Equal(["One-shots", "Rime of the Frostmaiden"], second.Items.Select(s => s.SystemName));
        Assert.Equal(["Backblaze B2", "NAS"], second.Items[1].Destinations);
    }

    [SkippableFact]
    public async Task Backup_destinations_count_copies_stored_size_and_schedules()
    {
        await Demo.LoadAsync();

        var page = await BackupsRepository.GetDestinationsAsync(1, 10);

        // Totals worked out from seed.sql: only Copied and Verified copies count as stored.
        Assert.Equal(
            [
                new DestinationSummary(1002, "Backblaze B2", DestinationKind.Rclone, "b2:planetarium-backups",
                    "demo/rclone/backblaze", true, 30, 1, 33_409_327_902, 2),
                new DestinationSummary(1001, "NAS", DestinationKind.Local, "/mnt/nas/foundry-backups",
                    null, true, 77, 0, 89_078_402_881, 6),
            ],
            page.Items);
    }

    [SkippableFact]
    public async Task Secret_values_are_stored_encrypted_and_read_back_in_plain_text()
    {
        await SecretValues.AddAsync("Main admin password", "correct horse battery staple");

        var stored = await Secrets.GetByIdAsync("Main admin password");
        Assert.NotNull(stored);
        Assert.DoesNotContain("horse", stored.ValueEncrypted);
        Assert.Equal("correct horse battery staple", await SecretValues.GetValueAsync("Main admin password"));

        await SecretValues.SetAsync("Main admin password", "new value");
        Assert.Equal("new value", await SecretValues.GetValueAsync("Main admin password"));
        Assert.Null(await SecretValues.GetValueAsync("missing"));
    }

    [SkippableFact]
    public async Task A_value_Planetarium_did_not_encrypt_is_reported_as_unreadable()
    {
        await Demo.LoadAsync();

        var error = await Assert.ThrowsAsync<Planetarium.Data.Security.SecretUnreadableException>(
            () => SecretValues.GetValueAsync("demo/licence/main"));
        Assert.DoesNotContain("DEMO-NOT-A-REAL-SECRET", error.Message);
    }

    [SkippableFact]
    public async Task A_licence_is_added_with_its_key_in_one_transaction()
    {
        var id = await Vault.AddLicenceAsync(new NewLicence("Main licence", SecretValues.Create("Main licence key", "AAAA-BBBB")));

        var licence = Assert.Single((await Vault.GetLicencesAsync(1, 10)).Items);
        Assert.Equal((id, "Main licence", "Main licence key"), (licence.Id, licence.Label, licence.KeySecret));
        Assert.Equal("AAAA-BBBB", await SecretValues.GetValueAsync("Main licence key"));

        // Same label: the licence insert fails, so the secret inserted before it is rolled back too.
        var error = await Assert.ThrowsAnyAsync<Exception>(() =>
            Vault.AddLicenceAsync(new NewLicence("Main licence", SecretValues.Create("Other key", "CCCC"))));
        Assert.Equal(ConstraintViolation.Duplicate, DbConstraint.Classify(error));
        Assert.Null(await Secrets.GetByIdAsync("Other key"));
    }

    [SkippableFact]
    public async Task A_licence_in_use_is_not_deleted_and_an_unused_one_goes_with_its_key()
    {
        var id = await Vault.AddLicenceAsync(new NewLicence("Main licence", SecretValues.Create("Main licence key", "AAAA")));
        var system = NewInstance("frostmaiden");
        system.LicenceId = id;
        await Instances.AddAsync(system);

        var inUse = await Assert.ThrowsAnyAsync<Exception>(() => Vault.DeleteLicenceAsync(id));
        Assert.Equal(ConstraintViolation.ForeignKey, DbConstraint.Classify(inUse));
        Assert.Single((await Vault.GetLicencesAsync(1, 10)).Items);
        var keyInUse = await Assert.ThrowsAnyAsync<Exception>(() => SecretValues.DeleteAsync("Main licence key"));
        Assert.Equal(ConstraintViolation.ForeignKey, DbConstraint.Classify(keyInUse));

        system.LicenceId = null;
        await Instances.UpdateAsync(system);
        Assert.True(await Vault.DeleteLicenceAsync(id));
        Assert.False(await Vault.DeleteLicenceAsync(id));
        Assert.Empty((await Vault.GetLicencesAsync(1, 10)).Items);
        Assert.Null(await Secrets.GetByIdAsync("Main licence key"));
    }

    [SkippableFact]
    public async Task The_foundry_login_is_listed_as_the_foundry_account()
    {
        await SecretValues.SetAsync(Planetarium.Core.Instances.FoundryAccount.UsernameSecret, "gm@example.com");
        await SecretValues.SetAsync(Planetarium.Core.Instances.FoundryAccount.PasswordSecret, "hunter2");

        var page = await Vault.GetSecretsAsync(1, 10);

        Assert.All(page.Items, s => Assert.Equal((SecretUse.FoundryAccount, "foundryvtt.com"), (s.Use!.Value, s.UsedBy)));
        Assert.Equal(2, page.TotalCount);
    }

    [SkippableFact]
    public async Task Keys_leave_out_licence_keys_and_the_foundry_login()
    {
        await Vault.AddLicenceAsync(new NewLicence("Main licence", SecretValues.Create("licence/Main licence", "AAAA")));
        await SecretValues.SetAsync(Planetarium.Core.Instances.FoundryAccount.UsernameSecret, "gm@example.com");
        await SecretValues.AddAsync("Main admin password", "s3cret");
        await Instances.AddWithKeysAsync(NewInstance("frostmaiden"), new NewSystemKeys(SecretValues.Create("Frostmaiden", "s3cret")));

        var page = await Vault.GetKeysAsync(1, 10);

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(
            [("Frostmaiden", (SecretUse?)SecretUse.AdminKey, (string?)"frostmaiden"),
             ("Main admin password", null, null)],
            page.Items.Select(k => (k.Name, k.Use, k.UsedBy)));
    }

    [SkippableFact]
    public async Task A_system_is_added_with_a_new_admin_key_and_licence_in_one_transaction()
    {
        var keys = new NewSystemKeys(
            SecretValues.Create("frostmaiden admin key", "s3cret"),
            new NewLicence("Frost licence", SecretValues.Create("Frost licence key", "AAAA")));

        var added = await Instances.AddWithKeysAsync(NewInstance("frostmaiden"), keys);

        var saved = await Instances.GetByIdAsync(added.Id);
        Assert.NotNull(saved);
        Assert.Equal("frostmaiden admin key", saved.AdminKeySecret);
        var licence = Assert.Single((await Vault.GetLicencesAsync(1, 10)).Items);
        Assert.Equal((saved.LicenceId, "Frost licence", "frostmaiden"), ((int?)licence.Id, licence.Label, Assert.Single(licence.Systems).Name));
        Assert.Equal("s3cret", await SecretValues.GetValueAsync("frostmaiden admin key"));
    }

    [SkippableFact]
    public async Task A_system_that_fails_to_insert_keeps_none_of_its_new_keys()
    {
        await Instances.AddAsync(NewInstance("frostmaiden"));
        var keys = new NewSystemKeys(
            SecretValues.Create("second admin key", "s3cret"),
            new NewLicence("Second licence", SecretValues.Create("Second licence key", "AAAA")));

        // Same service name: the instance insert, the last one, fails.
        var error = await Assert.ThrowsAnyAsync<Exception>(() => Instances.AddWithKeysAsync(NewInstance("frostmaiden", "Other"), keys));

        Assert.Equal(ConstraintViolation.Duplicate, DbConstraint.Classify(error));
        Assert.Empty((await Vault.GetLicencesAsync(1, 10)).Items);
        Assert.Empty((await Vault.GetSecretsAsync(1, 10)).Items);
    }

    [SkippableFact]
    public async Task A_system_takes_an_unused_admin_key_and_a_used_one_is_refused()
    {
        await SecretValues.AddAsync("Main admin password", "s3cret");
        var first = NewInstance("frostmaiden");
        first.AdminKeySecret = "Main admin password";

        await Instances.AddWithKeysAsync(first, new NewSystemKeys());

        var keys = await Vault.GetKeysAsync(1, 10);
        Assert.Equal((SecretUse.AdminKey, "frostmaiden"), (Assert.Single(keys.Items).Use!.Value, keys.Items[0].UsedBy));

        // Each system has its own admin key (unique key): a second system can't point at the same one.
        var second = NewInstance("strahd");
        second.AdminKeySecret = "Main admin password";
        var error = await Assert.ThrowsAnyAsync<Exception>(() => Instances.AddWithKeysAsync(second, new NewSystemKeys()));
        Assert.Equal(ConstraintViolation.Duplicate, DbConstraint.Classify(error));
    }

    [SkippableFact]
    public async Task Renaming_a_key_keeps_its_value_and_what_uses_it()
    {
        await Instances.AddWithKeysAsync(NewInstance("frostmaiden"), new NewSystemKeys(SecretValues.Create("Frostmaiden", "s3cret")));
        await SecretValues.AddAsync("Taken", "other");

        Assert.True(await Vault.RenameKeyAsync("Frostmaiden", "Frostmaiden admin"));

        Assert.Equal("Frostmaiden admin", (await Instances.GetByServiceNameAsync("frostmaiden"))!.AdminKeySecret);
        Assert.Equal("s3cret", await SecretValues.GetValueAsync("Frostmaiden admin"));
        Assert.False(await SecretValues.ExistsAsync("Frostmaiden"));
        Assert.False(await Vault.RenameKeyAsync("Frostmaiden", "Anything"));

        // A taken name is refused by the primary key and nothing changes.
        var error = await Assert.ThrowsAnyAsync<Exception>(() => Vault.RenameKeyAsync("Frostmaiden admin", "Taken"));
        Assert.Equal(ConstraintViolation.Duplicate, DbConstraint.Classify(error));
        Assert.Equal("Frostmaiden admin", (await Instances.GetByServiceNameAsync("frostmaiden"))!.AdminKeySecret);
        Assert.Equal("other", await SecretValues.GetValueAsync("Taken"));
    }

    [SkippableFact]
    public async Task Renaming_a_licence_key_moves_the_licence_with_it()
    {
        var id = await Vault.AddLicenceAsync(new NewLicence("Main licence", SecretValues.Create("licence/Main licence", "AAAA")));

        await Vault.RenameKeyAsync("licence/Main licence", "licence/Renamed");

        Assert.Equal("licence/Renamed", (await Licences.GetByIdAsync(id))!.KeySecret);
    }

    [SkippableFact]
    public async Task A_system_can_use_an_existing_licence_without_new_keys()
    {
        var licenceId = await Vault.AddLicenceAsync(new NewLicence("Main licence", SecretValues.Create("Main licence key", "AAAA")));
        var system = NewInstance("frostmaiden");
        system.LicenceId = licenceId;

        var added = await Instances.AddWithKeysAsync(system, new NewSystemKeys());

        Assert.Equal(licenceId, (await Instances.GetByIdAsync(added.Id))!.LicenceId);
        Assert.Single((await Vault.GetSecretsAsync(1, 10)).Items);
    }
}

public sealed class SqlRepositoryTests() : RepositoryTestBase(QueryMode.Sql);

public sealed class LinqRepositoryTests() : RepositoryTestBase(QueryMode.Linq);

public sealed class MySqlSqlRepositoryTests() : RepositoryTestBase(QueryMode.Sql, DatabaseProvider.MySql);

public sealed class MySqlLinqRepositoryTests() : RepositoryTestBase(QueryMode.Linq, DatabaseProvider.MySql);
