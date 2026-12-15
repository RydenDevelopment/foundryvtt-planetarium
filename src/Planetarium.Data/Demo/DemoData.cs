using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Planetarium.Data.Demo;

/// <summary>
/// Temporary, for the course presentation: loads and removes the demo data in course-project/sql/seed.sql and
/// course-project/sql/seed-remove.sql. Each script runs as written, in one transaction, on whichever database
/// Planetarium uses; if any statement fails nothing is kept. Remove this (and the Settings section)
/// after the course.
/// </summary>
public sealed class DemoData(IDbContextFactory<PlanetariumDbContext> factory)
{
    /// <summary>The settings row seed.sql adds; its presence means the demo data is loaded.</summary>
    public const string MarkerSetting = "demo.loaded";

    public Task LoadAsync(CancellationToken ct = default) => RunAsync("seed.sql", ct);

    public Task RemoveAsync(CancellationToken ct = default) => RunAsync("seed-remove.sql", ct);

    private async Task RunAsync(string script, CancellationToken ct)
    {
        var sql = await ReadScriptAsync(script);
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The whole file as one command: both MySQL's and SQLite's ADO.NET drivers run several statements.
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task<string> ReadScriptAsync(string script)
    {
        var name = $"Planetarium.Data.Demo.{script}";
        await using var stream = typeof(DemoData).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The demo script {script} isn't built into Planetarium.Data.");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }
}
