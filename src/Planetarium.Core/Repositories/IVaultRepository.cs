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

/// <summary>The tables that keep a key in <c>secrets</c>.</summary>
public enum SecretUse { LicenceKey, AdminKey, DestinationCredentials, NotificationTarget }
