using Microsoft.Extensions.Configuration;
using Planetarium.Data;

namespace Planetarium.Data.Tests;

public sealed class StorageOptionsTests
{
    [Theory]
    [InlineData("Sql", QueryMode.Sql)]
    [InlineData("Linq", QueryMode.Linq)]
    [InlineData("RawSql", QueryMode.Sql)] // the 0.1.0 name still works
    [InlineData("rawsql", QueryMode.Sql)]
    public void Read_maps_the_query_mode(string value, QueryMode expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("Storage:QueryMode", value), new("Storage:Provider", "Sqlite")])
            .Build();

        var options = StorageOptions.Read(configuration);

        Assert.Equal(expected, options.QueryMode);
        Assert.Equal(DatabaseProvider.Sqlite, options.Provider);
    }
}
