using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>The Vault with hand-written SQL (<see cref="VaultQueries"/>).</summary>
public sealed class SqlVaultRepository(IDbContextFactory<PlanetariumDbContext> contextFactory, ISqlDialect dialect) : IVaultRepository
{
    public async Task<PagedResult<LicenceSummary>> GetLicencesAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(LicenceQueries.Count, [], ct));
        var licences = await db.ReadAsync(VaultQueries.Licences, PageParams(db, page, pageSize), r => new
        {
            Id = Convert.ToInt32(r["id"]),
            Label = (string)r["label"],
            KeySecret = (string)r["key_secret"],
            KeyUpdatedUtc = Utc(r["key_updated_utc"]),
            CreatedUtc = Utc(r["created_utc"]),
        }, ct);
        var systems = await db.ReadAsync(VaultQueries.LicensedSystems, PageParams(db, page, pageSize), r => new
        {
            LicenceId = Convert.ToInt32(r["licence_id"]),
            System = new LicensedSystem(
                Convert.ToInt32(r["id"]),
                (string)r["name"],
                !r.IsDBNull(r.GetOrdinal("archived_utc"))),
        }, ct);

        var items = licences
            .Select(l => new LicenceSummary(l.Id, l.Label, l.KeySecret, l.KeyUpdatedUtc, l.CreatedUtc,
                systems.Where(s => s.LicenceId == l.Id).Select(s => s.System).ToList()))
            .ToList();
        return new PagedResult<LicenceSummary>(items, total, page, pageSize);
    }

    public async Task<PagedResult<SecretSummary>> GetSecretsAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(SecretQueries.Count, [], ct));
        var items = await db.ReadAsync(VaultQueries.Secrets, PageParams(db, page, pageSize), r => new SecretSummary(
            (string)r["name"],
            Utc(r["updated_utc"]),
            r.GetNullableString("used_for") is { } use ? Enum.Parse<SecretUse>(use) : null,
            r.GetNullableString("used_by")), ct);
        return new PagedResult<SecretSummary>(items, total, page, pageSize);
    }

    public async Task<PagedResult<SecretSummary>> GetKeysAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = Convert.ToInt32(await db.ScalarAsync(VaultQueries.KeyCount, [], ct));
        var items = await db.ReadAsync(VaultQueries.Keys, PageParams(db, page, pageSize), r => new SecretSummary(
            (string)r["name"],
            Utc(r["updated_utc"]),
            r.GetNullableString("used_for") is { } use ? Enum.Parse<SecretUse>(use) : null,
            r.GetNullableString("used_by")), ct);
        return new PagedResult<SecretSummary>(items, total, page, pageSize);
    }

    /// <summary>Copy the key under its new name, move every reference to it, delete the old row: one transaction.</summary>
    public async Task<bool> RenameKeyAsync(string name, string newName, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        DbParameter[] Names() => [db.Param("@OldName", name), db.Param("@NewName", newName)];

        // A taken new name fails here (primary key), before anything has changed.
        if (await db.Database.ExecuteSqlRawAsync(VaultQueries.CopyKey, Names(), ct) == 0)
        {
            return false;
        }

        foreach (var sql in new[] { VaultQueries.MoveAdminKeyReferences, VaultQueries.MoveLicenceKeyReferences,
                     VaultQueries.MoveDestinationReferences, VaultQueries.MoveNotificationReferences })
        {
            await db.Database.ExecuteSqlRawAsync(sql, Names(), ct);
        }

        await db.Database.ExecuteSqlRawAsync(SecretQueries.Delete, [db.Param("@Name", name)], ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>INSERT the secret, INSERT the licence, read its id: one transaction.</summary>
    public async Task<int> AddLicenceAsync(NewLicence licence, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;

        await db.Database.ExecuteSqlRawAsync(SecretQueries.Insert,
            [db.Param("@Name", licence.Key.Name), db.Param("@ValueEncrypted", licence.Key.ValueEncrypted), db.Param("@UpdatedUtc", now)], ct);
        await db.Database.ExecuteSqlRawAsync(LicenceQueries.Insert,
            [db.Param("@Label", licence.Label), db.Param("@KeySecret", licence.Key.Name), db.Param("@CreatedUtc", now)], ct);
        var id = Convert.ToInt32(await db.ScalarAsync(dialect.LastInsertIdSql, [], ct));

        await transaction.CommitAsync(ct);
        return id;
    }

    /// <summary>Find the key's secret, DELETE the licence, DELETE the secret: one transaction.</summary>
    public async Task<bool> DeleteLicenceAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        if (await db.ScalarAsync(VaultQueries.LicenceKeySecret, [db.Param("@Id", id)], ct) is not string keySecret)
        {
            return false;
        }

        // Fails while a system uses the licence (RESTRICT); the transaction is then rolled back.
        await db.Database.ExecuteSqlRawAsync(LicenceQueries.Delete, [db.Param("@Id", id)], ct);
        await db.Database.ExecuteSqlRawAsync(SecretQueries.Delete, [db.Param("@Name", keySecret)], ct);

        await transaction.CommitAsync(ct);
        return true;
    }

    private static DbParameter[] PageParams(DbContext db, int page, int pageSize) =>
        [db.Param("@Skip", Paging.Skip(page, pageSize)), db.Param("@Take", pageSize)];

    private static DateTime Utc(object value) => DateTime.SpecifyKind(Convert.ToDateTime(value), DateTimeKind.Utc);
}
