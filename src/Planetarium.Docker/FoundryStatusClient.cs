using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>Asks a Foundry server for GET /api/status.</summary>
public sealed class FoundryStatusClient(HttpClient http, FoundryUserAccounts accounts)
{
    public const string HttpClientName = "foundry-status";

    /// <summary>Tries each address in turn; the first that answers wins. Never throws.</summary>
    public async Task<FoundryStatus> GetAsync(IEnumerable<Uri> candidates, CancellationToken ct)
    {
        foreach (var baseAddress in candidates)
        {
            try
            {
                var dto = await http.GetFromJsonAsync<StatusDto>(new Uri(baseAddress, "api/status"), ct);
                if (dto is not null)
                {
                    var userAccounts = dto.Active && dto.World is not null
                        ? await accounts.CountAsync(baseAddress, dto.World, ct)
                        : null;
                    return new FoundryStatus(true, dto.Active, dto.Version, dto.World, dto.System, dto.SystemVersion,
                        dto.Users ?? 0, userAccounts);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                // Not reachable on this address (or not Foundry); try the next one.
            }
        }

        return FoundryStatus.Unreachable;
    }

    // Foundry's /api/status: {"active":true,"version":"14.371","world":"my-world","system":"dnd5e",
    // "systemVersion":"5.2.0","users":3,"uptime":1234.5}; without a running world only "active" and "version".
    private sealed record StatusDto(
        [property: JsonPropertyName("active")] bool Active,
        [property: JsonPropertyName("version")] string? Version,
        [property: JsonPropertyName("world")] string? World,
        [property: JsonPropertyName("system")] string? System,
        [property: JsonPropertyName("systemVersion")] string? SystemVersion,
        [property: JsonPropertyName("users")] int? Users);
}
