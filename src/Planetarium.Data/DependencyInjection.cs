using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Linq;
using Planetarium.Data.Repositories.RawSql;

namespace Planetarium.Data;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database and repositories. Reads "Storage:Provider" (MySql | Sqlite)
    /// and "Storage:QueryMode" (RawSql | Linq) once, at startup.
    /// Connection strings: "ConnectionStrings:MySql" / "ConnectionStrings:Sqlite".
    /// </summary>
    public static IServiceCollection AddPlanetariumData(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>() ?? new StorageOptions();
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
            case QueryMode.RawSql:
                services.AddSingleton<IInstanceRepository, RawSqlInstanceRepository>();
                services.AddSingleton<IWorldRepository, RawSqlWorldRepository>();
                break;

            case QueryMode.Linq:
                services.AddSingleton<IInstanceRepository, LinqInstanceRepository>();
                services.AddSingleton<IWorldRepository, LinqWorldRepository>();
                break;

            default:
                throw new InvalidOperationException($"Unknown Storage:QueryMode '{options.QueryMode}'.");
        }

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
