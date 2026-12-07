using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Planetarium.Data;

// Used only by `dotnet ef migrations add`. No database connection is made.

internal sealed class MySqlDesignTimeFactory : IDesignTimeDbContextFactory<MySqlPlanetariumDbContext>
{
    public MySqlPlanetariumDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MySqlPlanetariumDbContext>()
            .UseMySQL("server=localhost;database=planetarium;user=planetarium;password=design-time")
            .Options);
}

internal sealed class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<SqlitePlanetariumDbContext>
{
    public SqlitePlanetariumDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqlitePlanetariumDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options);
}
