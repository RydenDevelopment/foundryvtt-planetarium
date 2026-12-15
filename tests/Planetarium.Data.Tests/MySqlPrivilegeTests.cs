using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySql.Data.MySqlClient;
using Planetarium.Core.Repositories;
using Planetarium.Data;

namespace Planetarium.Data.Tests;

/// <summary>
/// Least privilege on MySQL (course-project/sql/security.sql): the migrations run as a user that owns the
/// database, the app runs as a user with only SELECT, INSERT, UPDATE and DELETE. Checks that the
/// app works as that user and that changing the schema is refused.
/// Runs only when PLANETARIUM_TEST_MYSQL is set; the user in it needs CREATE USER and GRANT OPTION
/// (root). Creates and drops its own database and user.
/// </summary>
public sealed class MySqlPrivilegeTests : IAsyncLifetime
{
    private const int CommandDenied = 1142;          // ER_TABLEACCESS_DENIED_ERROR
    private const int SpecificAccessDenied = 1227;   // ER_SPECIFIC_ACCESS_DENIED_ERROR

    private readonly string database = $"planetarium_test_{Guid.NewGuid():N}";
    private readonly string appUser = $"pt_app_{Guid.NewGuid():N}"[..20];
    private readonly string appPassword = Guid.NewGuid().ToString("N");
    private readonly string ownerConnection = "";
    private readonly string appConnection = "";
    private ServiceProvider? services;

    public MySqlPrivilegeTests()
    {
        var server = Environment.GetEnvironmentVariable(RepositoryTestBase.MySqlEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(server))
        {
            return;
        }

        ownerConnection = new MySqlConnectionStringBuilder(server) { Database = database }.ConnectionString;
        appConnection = new MySqlConnectionStringBuilder(server)
        {
            Database = database,
            UserID = appUser,
            Password = appPassword,
        }.ConnectionString;
    }

    public async Task InitializeAsync()
    {
        if (ownerConnection.Length == 0)
        {
            return;
        }

        // The app is configured as in deploy/compose.yaml: its own user, plus a migrations user.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Provider"] = "MySql",
                ["Storage:QueryMode"] = "Sql",
                ["ConnectionStrings:MySql"] = appConnection,
                ["ConnectionStrings:MySqlMigrations"] = ownerConnection,
            })
            .Build();
        services = new ServiceCollection().AddPlanetariumData(configuration).BuildServiceProvider();

        // Migrating as the owner creates the database; the app user doesn't exist yet, so this
        // also shows the migrations don't use the app's connection.
        await services.MigratePlanetariumDatabaseAsync();

        await AsOwner($"""
            CREATE USER '{appUser}'@'%' IDENTIFIED BY '{appPassword}';
            GRANT SELECT, INSERT, UPDATE, DELETE ON {database}.* TO '{appUser}'@'%';
            """);
    }

    public async Task DisposeAsync()
    {
        if (ownerConnection.Length == 0)
        {
            return;
        }

        await AsOwner($"DROP USER IF EXISTS '{appUser}'@'%'; DROP DATABASE IF EXISTS {database};");
        if (services is not null)
        {
            await services.DisposeAsync();
        }
    }

    [SkippableFact]
    public async Task The_app_user_reads_and_writes_rows()
    {
        SkipWithoutMySql();
        var instances = services!.GetRequiredService<IInstanceRepository>();
        var demo = services!.GetRequiredService<Planetarium.Data.Demo.DemoData>();
        var reports = services!.GetRequiredService<IReportRepository>();

        await demo.LoadAsync();                                   // INSERT and UPDATE
        Assert.NotEmpty(await reports.BackupsPerSystemAsync());   // SELECT through the view

        var added = await instances.AddAsync(new()
        {
            Name = "Privileges", ServiceName = "privileges", FoundryVersion = "14.371", Mode = Core.Domain.InstanceMode.Dedicated,
        });
        Assert.True(await instances.DeleteAsync(added.Id));        // DELETE

        await demo.RemoveAsync();
        Assert.Equal(0, (await instances.SearchAsync(new InstanceSearch())).TotalCount);
    }

    [SkippableTheory]
    [InlineData("DROP TABLE instances", CommandDenied)]
    [InlineData("ALTER TABLE instances ADD COLUMN x int", CommandDenied)]
    [InlineData("CREATE TABLE x (id int)", CommandDenied)]
    [InlineData("CREATE VIEW v_x AS SELECT 1 AS one", CommandDenied)]
    [InlineData("SELECT * FROM mysql.user", CommandDenied)]
    [InlineData("CREATE USER 'pt_intruder'@'%' IDENTIFIED BY 'x'", SpecificAccessDenied)]
    public async Task The_app_user_cannot_change_the_schema_or_read_other_databases(string sql, int error)
    {
        SkipWithoutMySql();

        await using var connection = new MySqlConnection(appConnection);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);

        var denied = await Assert.ThrowsAsync<MySqlException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(error, denied.Number);
    }

    private void SkipWithoutMySql() =>
        Skip.If(ownerConnection.Length == 0, $"Set {RepositoryTestBase.MySqlEnvironmentVariable} to run the MySQL tests.");

    private async Task AsOwner(string sql)
    {
        // Without a database: the owner's connection string names one that may not exist yet.
        var builder = new MySqlConnectionStringBuilder(ownerConnection) { Database = "" };
        await using var connection = new MySqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
