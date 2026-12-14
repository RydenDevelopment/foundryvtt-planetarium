using Planetarium.Core.Domain;
using Planetarium.Core.Repositories;
using Planetarium.Core.Security;

namespace Planetarium.Data.Security;

/// <summary>
/// Reads and writes secret values in plain text for the rest of the app, and stores them encrypted.
/// The only place that encrypts or decrypts a secret. Works in both query modes (it uses the secrets
/// repository).
/// </summary>
public sealed class SecretStore(IRepository<Secret, string> secrets, ISecretProtector protector)
{
    /// <summary>The longest name a secret can have (<c>secrets.name</c> is varchar(100)).</summary>
    public const int MaxNameLength = 100;

    /// <summary>The decrypted value, or null if there is no secret with that name.</summary>
    /// <exception cref="SecretUnreadableException">The value exists but can't be decrypted.</exception>
    public async Task<string?> GetValueAsync(string name, CancellationToken ct = default)
    {
        var secret = await secrets.GetByIdAsync(name, ct);
        if (secret is null)
        {
            return null;
        }

        return protector.TryUnprotect(secret.ValueEncrypted, out var value)
            ? value
            : throw new SecretUnreadableException(name);
    }

    public async Task<bool> ExistsAsync(string name, CancellationToken ct = default) =>
        await secrets.GetByIdAsync(name, ct) is not null;

    /// <summary>A new secret with this name, encrypted, ready to insert (for transactions that add one).</summary>
    /// <summary>
    /// The secret name for a new licence's key: <c>licence/&lt;label&gt;</c>, never shown in the UI. If that
    /// name is taken (a licence renamed since), a number is added: <c>licence/Main (2)</c>.
    /// </summary>
    public async Task<string> LicenceKeyNameAsync(string label, CancellationToken ct = default)
    {
        const string prefix = "licence/";
        for (var n = 1; ; n++)
        {
            var suffix = n == 1 ? "" : $" ({n})";
            var room = MaxNameLength - prefix.Length - suffix.Length;
            var name = prefix + (label.Length > room ? label[..room] : label) + suffix;
            if (!await ExistsAsync(name, ct))
            {
                return name;
            }
        }
    }

    public Secret Create(string name, string value) => new() { Name = name, ValueEncrypted = protector.Protect(value) };

    /// <summary>Adds a secret. Fails if the name is taken (primary key).</summary>
    public Task AddAsync(string name, string value, CancellationToken ct = default) =>
        secrets.AddAsync(Create(name, value), ct);

    /// <summary>Replaces the value of an existing secret.</summary>
    /// <returns>False if there is no secret with that name.</returns>
    public Task<bool> ReplaceAsync(string name, string value, CancellationToken ct = default) =>
        secrets.UpdateAsync(Create(name, value), ct);

    /// <summary>Adds the secret or replaces its value.</summary>
    public async Task SetAsync(string name, string value, CancellationToken ct = default)
    {
        if (!await ReplaceAsync(name, value, ct))
        {
            await AddAsync(name, value, ct);
        }
    }

    /// <summary>Deletes a secret. The database refuses while something still uses it (ON DELETE RESTRICT).</summary>
    public Task<bool> DeleteAsync(string name, CancellationToken ct = default) => secrets.DeleteAsync(name, ct);
}

/// <summary>A stored secret that can't be decrypted. The message never contains the value.</summary>
public sealed class SecretUnreadableException(string name)
    : Exception($"The key \"{name}\" can't be read. It was saved with an encryption key Planetarium no longer has, or it is demo data. Set it again in the Vault.")
{
    public string SecretName { get; } = name;
}
