using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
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

        var factory = services.GetRequiredService<IDbContextFactory<PlanetariumDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.MigrateAsync(ct);
    }

    private static string RequireConnectionString(IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name)
        ?? throw new InvalidOperationException($"Missing connection string 'ConnectionStrings:{name}'.");
}
