using Planetarium.Core.Instances;

namespace Planetarium.Data.Security;

/// <summary>
/// The foundryvtt.com login from the Vault (<see cref="FoundryAccount"/>). The licence key and admin key
/// are picked per system in New system, so they are never filled in here.
/// </summary>
public sealed class VaultFoundryCredentials(SecretStore store) : IFoundryCredentials
{
    public async Task<FoundryCredentials?> GetAsync(CancellationToken ct = default)
    {
        try
        {
            var username = await store.GetValueAsync(FoundryAccount.UsernameSecret, ct);
            var password = await store.GetValueAsync(FoundryAccount.PasswordSecret, ct);
            return username is null && password is null ? null : new FoundryCredentials(username, password, null, null);
        }
        catch (SecretUnreadableException)
        {
            // Saved with a key ring that is gone: treat as not set up, so New system asks for a download link.
            return null;
        }
    }
}
