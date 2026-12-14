namespace Planetarium.Core.Repositories;

/// <summary>
/// Reads the Vault: licences and the secrets (keys) Planetarium keeps. Read-only views for the Vault page;
/// adding, editing and deleting go through <see cref="IRepository{TEntity, TKey}"/> for licences and secrets.
/// Secret values are never read here.
/// </summary>
public interface IVaultRepository
{
    /// <summary>One page of licences by label, each with the systems that use it.</summary>
    Task<PagedResult<LicenceSummary>> GetLicencesAsync(int page, int pageSize, CancellationToken ct = default);

    /// <summary>One page of secrets by name, each with what uses it. Never the value.</summary>
    Task<PagedResult<SecretSummary>> GetSecretsAsync(int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// One page of keys by name, each with what uses it: every secret except licence keys (the licence
    /// list holds them) and the foundryvtt.com login (its own section). Never the value.
    /// </summary>
    Task<PagedResult<SecretSummary>> GetKeysAsync(int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// Renames a key and moves everything that uses it to the new name, in one transaction. The value is
    /// unchanged. Fails with a duplicate-key error if the new name is taken.
    /// </summary>
    /// <returns>False if there is no key with that name.</returns>
    Task<bool> RenameKeyAsync(string name, string newName, CancellationToken ct = default);

    /// <summary>Adds a licence and the secret that holds its key, in one transaction.</summary>
    /// <returns>The new licence's id.</returns>
    Task<int> AddLicenceAsync(NewLicence licence, CancellationToken ct = default);

    /// <summary>
    /// Deletes a licence and the secret that holds its key, in one transaction. The database refuses while a
    /// system uses the licence (ON DELETE RESTRICT); nothing is deleted then.
    /// </summary>
    /// <returns>False if there is no licence with that id.</returns>
    Task<bool> DeleteLicenceAsync(int id, CancellationToken ct = default);
}

/// <param name="KeySecret">The name of the secret that holds the key.</param>
/// <param name="KeyUpdatedUtc">When the key was last set.</param>
/// <param name="Systems">The systems that use the licence, by name. More than one means it is shared.</param>
public sealed record LicenceSummary(
    int Id,
    string Label,
    string KeySecret,
    DateTime KeyUpdatedUtc,
    DateTime CreatedUtc,
    IReadOnlyList<LicensedSystem> Systems)
{
    public bool IsShared => Systems.Count > 1;
}

/// <param name="Archived">True if the system is archived (it still holds the licence).</param>
public sealed record LicensedSystem(int Id, string Name, bool Archived);

/// <param name="Use">What the secret is for; null when nothing uses it.</param>
/// <param name="UsedBy">The label or name of what uses it; null when nothing does.</param>
public sealed record SecretSummary(string Name, DateTime UpdatedUtc, SecretUse? Use, string? UsedBy);

/// <summary>What a secret is for: the tables that keep a key in <c>secrets</c>, or the foundryvtt.com login.</summary>
public enum SecretUse { LicenceKey, AdminKey, DestinationCredentials, NotificationTarget, FoundryAccount }
