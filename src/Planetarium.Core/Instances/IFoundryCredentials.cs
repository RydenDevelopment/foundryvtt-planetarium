namespace Planetarium.Core.Instances;

/// <summary>
/// Where the values for a new Foundry server come from. Today a JSON file (the test stack's
/// secrets/dev.json); later the Vault. Callers don't know or care which.
/// </summary>
public interface IFoundryCredentials
{
    /// <summary>The credentials, or null if none are set up. Never throws for a missing source.</summary>
    Task<FoundryCredentials?> GetAsync(CancellationToken ct = default);
}

/// <summary>What a new Foundry server needs. Each value may be missing; the caller says which it needs.</summary>
/// <param name="Username">foundryvtt.com login, used by the container to download Foundry.</param>
/// <param name="Password">foundryvtt.com password.</param>
/// <param name="LicenceKey">The Foundry licence key for the server.</param>
/// <param name="AdminKey">Password for Foundry's setup screen.</param>
public sealed record FoundryCredentials(string? Username, string? Password, string? LicenceKey, string? AdminKey)
{
    public bool CanDownload => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);

    /// <summary>Never print the values, e.g. in logs or exception messages.</summary>
    public override string ToString() => $"FoundryCredentials(login: {(CanDownload ? "set" : "missing")})";
}
