using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;
using Planetarium.Core.Instances;
using Planetarium.Core.Repositories;

namespace Planetarium.Data.Repositories.Linq;

/// <summary>The Vault with EF Core LINQ; the same results as the hand-written SQL.</summary>
public sealed class LinqVaultRepository(IDbContextFactory<PlanetariumDbContext> contextFactory) : IVaultRepository
{
    public async Task<PagedResult<LicenceSummary>> GetLicencesAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = await db.Licences.CountAsync(ct);
        var licences = await (
                from l in db.Licences
                join s in db.Secrets on l.KeySecret equals s.Name
                orderby l.Label, l.Id
                select new { l.Id, l.Label, l.KeySecret, KeyUpdatedUtc = s.UpdatedUtc, l.CreatedUtc })
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .ToListAsync(ct);

        var ids = licences.Select(l => l.Id).ToList();
        var systems = await db.Instances
            .Where(i => i.LicenceId != null && ids.Contains(i.LicenceId.Value))
            .OrderBy(i => i.Name).ThenBy(i => i.Id)
            .Select(i => new { LicenceId = i.LicenceId!.Value, i.Id, i.Name, Archived = i.ArchivedUtc != null })
            .ToListAsync(ct);

        var items = licences
            .Select(l => new LicenceSummary(l.Id, l.Label, l.KeySecret,
                DateTime.SpecifyKind(l.KeyUpdatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(l.CreatedUtc, DateTimeKind.Utc),
                systems.Where(s => s.LicenceId == l.Id).Select(s => new LicensedSystem(s.Id, s.Name, s.Archived)).ToList()))
            .ToList();
        return new PagedResult<LicenceSummary>(items, total, page, pageSize);
    }

    public async Task<PagedResult<SecretSummary>> GetSecretsAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var total = await db.Secrets.CountAsync(ct);
        var rows = await (
                from s in db.Secrets
                join l in db.Licences on s.Name equals l.KeySecret into ls
                from l in ls.DefaultIfEmpty()
                join i in db.Instances on s.Name equals i.AdminKeySecret into isys
                from i in isys.DefaultIfEmpty()
                join d in db.BackupDestinations on s.Name equals d.CredentialsSecret into ds
                from d in ds.DefaultIfEmpty()
                join t in db.NotificationTargets on s.Name equals t.TargetSecret into ts
                from t in ts.DefaultIfEmpty()
                orderby s.Name
                select new
                {
                    s.Name,
                    s.UpdatedUtc,
                    Licence = l != null ? l.Label : null,
                    System = i != null ? i.Name : null,
                    Destination = d != null ? d.Name : null,
                    Target = t != null ? t.Name : null,
                })
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .ToListAsync(ct);

        var items = rows.Select(r =>
        {
            SecretUse? use = r.Licence is not null ? SecretUse.LicenceKey
                : r.System is not null ? SecretUse.AdminKey
                : r.Destination is not null ? SecretUse.DestinationCredentials
                : r.Target is not null ? SecretUse.NotificationTarget
                : r.Name is FoundryAccount.UsernameSecret or FoundryAccount.PasswordSecret ? SecretUse.FoundryAccount
                : null;
            return new SecretSummary(r.Name, DateTime.SpecifyKind(r.UpdatedUtc, DateTimeKind.Utc), use,
                r.Licence ?? r.System ?? r.Destination ?? r.Target
                ?? (use == SecretUse.FoundryAccount ? "foundryvtt.com" : null));
        }).ToList();
        return new PagedResult<SecretSummary>(items, total, page, pageSize);
    }

    public async Task<PagedResult<SecretSummary>> GetKeysAsync(int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        await using var db = await contextFactory.CreateDbContextAsync(ct);

        var keys = db.Secrets.Where(s => !db.Licences.Any(l => l.KeySecret == s.Name)
            && s.Name != FoundryAccount.UsernameSecret && s.Name != FoundryAccount.PasswordSecret);
        var total = await keys.CountAsync(ct);
        var rows = await (
                from s in keys
                join i in db.Instances on s.Name equals i.AdminKeySecret into isys
                from i in isys.DefaultIfEmpty()
                join d in db.BackupDestinations on s.Name equals d.CredentialsSecret into ds
                from d in ds.DefaultIfEmpty()
                join t in db.NotificationTargets on s.Name equals t.TargetSecret into ts
                from t in ts.DefaultIfEmpty()
                orderby s.Name
                select new
                {
                    s.Name,
                    s.UpdatedUtc,
                    System = i != null ? i.Name : null,
                    Destination = d != null ? d.Name : null,
                    Target = t != null ? t.Name : null,
                })
            .Skip(Paging.Skip(page, pageSize)).Take(pageSize)
            .ToListAsync(ct);

        var items = rows.Select(r =>
        {
            SecretUse? use = r.System is not null ? SecretUse.AdminKey
                : r.Destination is not null ? SecretUse.DestinationCredentials
                : r.Target is not null ? SecretUse.NotificationTarget
                : null;
            return new SecretSummary(r.Name, DateTime.SpecifyKind(r.UpdatedUtc, DateTimeKind.Utc), use,
                r.System ?? r.Destination ?? r.Target);
        }).ToList();
        return new PagedResult<SecretSummary>(items, total, page, pageSize);
    }

    public async Task<bool> RenameKeyAsync(string name, string newName, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The name is the key, which EF can't change in place: add a copy, move the references, remove the old one.
        var old = await db.Secrets.AsNoTracking().FirstOrDefaultAsync(s => s.Name == name, ct);
        if (old is null)
        {
            return false;
        }

        db.Secrets.Add(new Secret { Name = newName, ValueEncrypted = old.ValueEncrypted, UpdatedUtc = old.UpdatedUtc });
        await db.SaveChangesAsync(ct);
        await db.Instances.Where(i => i.AdminKeySecret == name).ExecuteUpdateAsync(s => s.SetProperty(i => i.AdminKeySecret, newName), ct);
        await db.Licences.Where(l => l.KeySecret == name).ExecuteUpdateAsync(s => s.SetProperty(l => l.KeySecret, newName), ct);
        await db.BackupDestinations.Where(d => d.CredentialsSecret == name)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.CredentialsSecret, newName), ct);
        await db.NotificationTargets.Where(t => t.TargetSecret == name)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.TargetSecret, newName), ct);
        await db.Secrets.Where(s => s.Name == name).ExecuteDeleteAsync(ct);

        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<int> AddLicenceAsync(NewLicence licence, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        var row = new Licence { Label = licence.Label, KeySecret = licence.Key.Name, CreatedUtc = now };
        db.Secrets.Add(new Secret { Name = licence.Key.Name, ValueEncrypted = licence.Key.ValueEncrypted, UpdatedUtc = now });
        db.Licences.Add(row);
        await db.SaveChangesAsync(ct); // one transaction; EF inserts the secret first (foreign key)
        return row.Id;
    }

    public async Task<bool> DeleteLicenceAsync(int id, CancellationToken ct = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var licence = await db.Licences.FindAsync([id], ct);
        if (licence is null)
        {
            return false;
        }

        db.Licences.Remove(licence);
        db.Secrets.Remove(new Secret { Name = licence.KeySecret, ValueEncrypted = "" });
        await db.SaveChangesAsync(ct); // one transaction; EF deletes the licence before its secret
        return true;
    }
}
