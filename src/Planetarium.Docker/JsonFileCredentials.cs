using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>
/// Temporary credentials source: a JSON file in the felddy secrets format (the test stack's
/// secrets/dev.json), at Foundry:CredentialsFile. Replaced by the Vault later.
/// </summary>
public sealed class JsonFileCredentials(IOptions<FoundryOptions> options) : IFoundryCredentials
{
    public async Task<FoundryCredentials?> GetAsync(CancellationToken ct = default)
    {
        var path = options.Value.CredentialsFile;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        await using var stream = File.OpenRead(path);
        var file = await JsonSerializer.DeserializeAsync<FileFormat>(stream, cancellationToken: ct);
        return file is null ? null : new FoundryCredentials(file.Username, file.Password, file.LicenceKey, file.AdminKey);
    }

    private sealed record FileFormat(
        [property: JsonPropertyName("foundry_username")] string? Username,
        [property: JsonPropertyName("foundry_password")] string? Password,
        [property: JsonPropertyName("foundry_license_key")] string? LicenceKey,
        [property: JsonPropertyName("foundry_admin_key")] string? AdminKey);
}
