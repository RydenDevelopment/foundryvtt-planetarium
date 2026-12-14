using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Repositories;
using Planetarium.Data.Repositories.Sql.Queries;

namespace Planetarium.Data.Repositories.Sql;

/// <summary>The Vault with hand-written SQL (<see cref="VaultQueries"/>).</summary>
public sealed class SqlVaultRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IVaultRepository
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

    private static DbParameter[] PageParams(DbContext db, int page, int pageSize) =>
        [db.Param("@Skip", Paging.Skip(page, pageSize)), db.Param("@Take", pageSize)];

    private static DateTime Utc(object value) => DateTime.SpecifyKind(Convert.ToDateTime(value), DateTimeKind.Utc);
}
