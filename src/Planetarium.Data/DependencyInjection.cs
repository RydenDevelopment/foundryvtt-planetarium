using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Core.Security;
using Planetarium.Data.Security;
using Planetarium.Data.Repositories.Linq;
using Planetarium.Data.Repositories.Sql;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database and repositories. Reads "Storage:Provider" (MySql | Sqlite)
    /// and "Storage:QueryMode" (Sql | Linq) once, at startup.
    /// Connection strings: "ConnectionStrings:MySql" / "ConnectionStrings:Sqlite".
    /// MySQL may add "ConnectionStrings:MySqlMigrations": a user that may change the schema, used only to
    /// apply migrations, so the user in "MySql" needs no more than SELECT, INSERT, UPDATE and DELETE.
    /// </summary>
    public static IServiceCollection AddPlanetariumData(this IServiceCollection services, IConfiguration configuration)
    {
        var options = StorageOptions.Read(configuration);
        services.AddSingleton(Options.Create(options));

        switch (options.Provider)
        {
            case DatabaseProvider.MySql:
                var mySql = RequireConnectionString(configuration, "MySql");
                services.AddDbContextFactory<MySqlPlanetariumDbContext>(o => o.UseMySQL(mySql));
                services.AddSingleton<IDbContextFactory<PlanetariumDbContext>>(sp =>
                    new ContextFactoryAdapter<MySqlPlanetariumDbContext>(
                        sp.GetRequiredService<IDbContextFactory<MySqlPlanetariumDbContext>>()));
                services.AddSingleton<ISqlDialect, MySqlDialect>();
                var migrations = configuration.GetConnectionString("MySqlMigrations");
                if (!string.IsNullOrWhiteSpace(migrations))
                {
                    services.AddSingleton(new MySqlMigrationsConnection(migrations));
                }
                break;

            case DatabaseProvider.Sqlite:
                var sqlite = RequireConnectionString(configuration, "Sqlite");
                services.AddDbContextFactory<SqlitePlanetariumDbContext>(o => o.UseSqlite(sqlite));
                services.AddSingleton<IDbContextFactory<PlanetariumDbContext>>(sp =>
                    new ContextFactoryAdapter<SqlitePlanetariumDbContext>(
                        sp.GetRequiredService<IDbContextFactory<SqlitePlanetariumDbContext>>()));
                services.AddSingleton<ISqlDialect, SqliteDialect>();
                break;

            default:
                throw new InvalidOperationException($"Unknown Storage:Provider '{options.Provider}'.");
        }

        switch (options.QueryMode)
        {
            case QueryMode.Sql:
                // Entities with extra queries have their own repository...
                services.AddSingleton<IInstanceRepository, SqlInstanceRepository>();
                services.AddSingleton<IWorldRepository, SqlWorldRepository>();
                services.AddSingleton<IReportRepository, SqlReportRepository>();
                services.AddSingleton<IEventRepository, SqlEventRepository>();
                services.AddSingleton<IVaultRepository, SqlVaultRepository>();
                services.AddSingleton<IBackupRepository, SqlBackupRepository>();
                // ...entities that only need CRUD use the generic one with their queries class.
                services.AddSingleton<IRepository<Licence, int>, SqlRepository<Licence, int, LicenceQueries>>();
                services.AddSingleton<IRepository<Secret, string>, SqlRepository<Secret, string, SecretQueries>>();
                services.AddSingleton<IRepository<Setting, string>, SqlRepository<Setting, string, SettingQueries>>();
                break;

            case QueryMode.Linq:
                services.AddSingleton<IInstanceRepository, LinqInstanceRepository>();
                services.AddSingleton<IWorldRepository, LinqWorldRepository>();
                services.AddSingleton<IReportRepository, LinqReportRepository>();
                services.AddSingleton<IEventRepository, LinqEventRepository>();
                services.AddSingleton<IVaultRepository, LinqVaultRepository>();
                services.AddSingleton<IBackupRepository, LinqBackupRepository>();
                // Any other entity gets the generic LINQ repository.
                services.AddSingleton(typeof(IRepository<,>), typeof(LinqRepository<,>));
                break;

            default:
                throw new InvalidOperationException($"Unknown Storage:QueryMode '{options.QueryMode}'.");
        }

        // Asking for the generic interface of an entity with its own repository gives that repository,
        // so its extra rules (such as the delete transactions) always apply.
        services.AddSingleton<IRepository<Instance, int>>(sp => sp.GetRequiredService<IInstanceRepository>());
        services.AddSingleton<IRepository<World, int>>(sp => sp.GetRequiredService<IWorldRepository>());

        // Secret values are encrypted with Data Protection. The app (Program.cs) keeps the key ring in
        // the data volume; without that call (e.g. in tests) the default key location is used.
        services.AddDataProtection();
        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        services.AddSingleton<SecretStore>();
        // The foundryvtt.com login new Foundry servers download with.
        services.AddSingleton<Planetarium.Core.Instances.IFoundryCredentials, VaultFoundryCredentials>();

        // Course demo data (temporary, see Demo/DemoData.cs).

        services.AddSingleton<Demo.DemoData>();

        return services;
    }

    /// <summary>Applies pending migrations if Storage:MigrateOnStartup is true.</summary>
    public static async Task MigratePlanetariumDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        var options = services.GetRequiredService<IOptions<StorageOptions>>().Value;
        if (!options.MigrateOnStartup)
        {
            return;
        }

        // MySQL with a separate migrations user: migrate as that user. The app's own user can't
        // change the schema.
        if (services.GetService<MySqlMigrationsConnection>() is { } migrations)
        {
            var migrationOptions = new DbContextOptionsBuilder<MySqlPlanetariumDbContext>()
                .UseMySQL(migrations.ConnectionString)
                .Options;
            await using var migrator = new MySqlPlanetariumDbContext(migrationOptions);
            await migrator.Database.MigrateAsync(ct);
            return;
        }

        var factory = services.GetRequiredService<IDbContextFactory<PlanetariumDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.MigrateAsync(ct);
    }

    private static string RequireConnectionString(IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name)
        ?? throw new InvalidOperationException($"Missing connection string 'ConnectionStrings:{name}'.");
}

/// <summary>"ConnectionStrings:MySqlMigrations": the MySQL user that applies migrations.</summary>
internal sealed record MySqlMigrationsConnection(string ConnectionString);
