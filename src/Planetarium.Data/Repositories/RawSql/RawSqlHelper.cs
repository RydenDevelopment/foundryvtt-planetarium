using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Planetarium.Data.Repositories.RawSql;

internal static class RawSqlHelper
{
    /// <summary>Creates a parameter of the right type for the current provider (MySQL or SQLite).</summary>
    public static DbParameter Param(this DbContext db, string name, object? value)
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        return parameter;
    }

    /// <summary>Runs an INSERT and returns the generated id, in one transaction on one connection.</summary>
    public static async Task<int> InsertAndGetIdAsync(
        this DbContext db, ISqlDialect dialect, string insertSql, DbParameter[] parameters, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(insertSql, parameters, ct);

        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = dialect.LastInsertIdSql;
        var id = Convert.ToInt32(await command.ExecuteScalarAsync(ct));

        await transaction.CommitAsync(ct);
        return id;
    }

    /// <summary>Runs a query that returns a single value (or null if there are no rows).</summary>
    public static async Task<object?> ScalarAsync(
        this DbContext db, string sql, DbParameter[] parameters, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = sql;
            command.Parameters.AddRange(parameters);
            var result = await command.ExecuteScalarAsync(ct);
            return result is DBNull ? null : result;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
