using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>Reads the felddy/foundryvtt image's tags from Docker Hub and keeps the plain versions ("14.371").</summary>
public sealed partial class DockerHubFoundryVersions(HttpClient http) : IFoundryVersions
{
    /// <summary>Newest tags first; a few pages cover the last major versions.</summary>
    private const int Pages = 3;

    public async Task<IReadOnlyList<string>> GetPublishedAsync(CancellationToken ct = default)
    {
        var versions = new List<string>();
        var url = $"https://hub.docker.com/v2/repositories/{FoundryContainerRules.FoundryImage}/tags?page_size=100";
        try
        {
            for (var page = 0; page < Pages && url is not null; page++)
            {
                var result = await http.GetFromJsonAsync<TagPage>(url, ct);
                versions.AddRange(result?.Results.Select(t => t.Name) ?? []);
                url = result?.Next;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // Offline or Docker Hub unavailable: use what we have (maybe nothing).
        }

        return Filter(versions);
    }

    /// <summary>Keeps "major.build" tags only (no "latest", "14", "14.371.0", "sha-..."), newest first.</summary>
    public static IReadOnlyList<string> Filter(IEnumerable<string> tags) => tags
        .Where(t => VersionTag().IsMatch(t))
        .Distinct()
        .OrderByDescending(t => int.Parse(t.Split('.')[0]))
        .ThenByDescending(t => int.Parse(t.Split('.')[1]))
        .ToList();

    [GeneratedRegex(@"^\d+\.\d+$")]
    private static partial Regex VersionTag();

    private sealed record TagPage(
        [property: JsonPropertyName("next")] string? Next,
        [property: JsonPropertyName("results")] List<Tag> Results);

    private sealed record Tag([property: JsonPropertyName("name")] string Name);
}
