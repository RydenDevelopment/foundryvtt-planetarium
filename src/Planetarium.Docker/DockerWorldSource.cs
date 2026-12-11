using System.Collections.Concurrent;
using System.Text.Json;
using Docker.DotNet;
using Docker.DotNet.Models;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>
/// Reads each world's world.json from a server's data, without signing in to Foundry and without running
/// anything inside the server: a short-lived helper container from the server's own image mounts its
/// data read-only, with no network, prints one line per world and is removed.
/// </summary>
public sealed class DockerWorldSource(IDockerClient docker) : IWorldSource
{
    /// <summary>Worlds change rarely; this keeps open pages from starting a helper every refresh.</summary>
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Prints {id, title, ...} per world folder; folders without a readable world.json are skipped.
    /// The background follows Foundry's own rule: the world's, else its game system's.
    /// </summary>
    private const string Script = """
        const fs = require("fs"), root = "/data/Data/worlds";
        const systemBackground = s => { try { return JSON.parse(fs.readFileSync(`/data/Data/systems/${s}/system.json`, "utf8")).background ?? null; } catch { return null; } };
        for (const id of fs.existsSync(root) ? fs.readdirSync(root) : []) {
          try {
            const w = JSON.parse(fs.readFileSync(`${root}/${id}/world.json`, "utf8"));
            console.log(JSON.stringify({ id, title: w.title, system: w.system, systemVersion: w.systemVersion,
              description: w.description ?? null, nextSession: w.nextSession ?? null,
              lastPlayed: w.lastPlayed ?? null, background: w.background || (w.system ? systemBackground(w.system) : null) }));
          } catch { }
        }
        """;

    private readonly ConcurrentDictionary<string, (IReadOnlyList<FoundWorld> Worlds, DateTime ReadUtc)> cache = new();

    public async Task<IReadOnlyList<FoundWorld>?> ListAsync(string serviceName, CancellationToken ct = default)
    {
        if (cache.TryGetValue(serviceName, out var cached) && DateTime.UtcNow - cached.ReadUtc < CacheFor)
        {
            return cached.Worlds;
        }

        try
        {
            var server = await docker.Containers.InspectContainerAsync(serviceName, ct);
            var data = server.Mounts?.FirstOrDefault(m => m.Destination == "/data");
            var source = data?.Type == "volume" ? data.Name : data?.Source;
            var image = server.Config?.Image;
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(image))
            {
                return null;
            }

            var output = await RunHelperAsync(image, source, serviceName, ct);
            var worlds = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(Parse)
                .OfType<FoundWorld>()
                .OrderBy(w => w.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
            cache[serviceName] = (worlds, DateTime.UtcNow);
            return worlds;
        }
        catch (Exception ex) when (ex is DockerApiException or HttpRequestException or IOException or OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<string> RunHelperAsync(string image, string source, string serviceName, CancellationToken ct)
    {
        var helper = await docker.Containers.CreateContainerAsync(new CreateContainerParameters
        {
            Image = image,
            Entrypoint = ["node", "-e", Script],
            User = "node",
            Labels = new Dictionary<string, string>
            {
                [FoundryContainerRules.HelperLabel] = "read-worlds",
                [FoundryContainerRules.InstanceLabel] = serviceName,
            },
            HostConfig = new HostConfig
            {
                Binds = [$"{source}:/data:ro"],
                NetworkMode = "none",
            },
        }, ct);

        try
        {
            await docker.Containers.StartContainerAsync(helper.ID, new ContainerStartParameters(), ct);
            await docker.Containers.WaitContainerAsync(helper.ID, ct);
            using var logs = await docker.Containers.GetContainerLogsAsync(helper.ID,
                new ContainerLogsParameters { ShowStdout = true }, ct);
            var (stdout, _) = await logs.ReadOutputToEndAsync(ct);
            return stdout;
        }
        finally
        {
            await docker.Containers.RemoveContainerAsync(helper.ID, new ContainerRemoveParameters { Force = true }, CancellationToken.None);
        }
    }

    public static FoundWorld? Parse(string line)
    {
        try
        {
            using var json = JsonDocument.Parse(line);
            var w = json.RootElement;
            string? Text(string name) => w.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;

            var id = Text("id");
            return id is null
                ? null
                : new FoundWorld(id, Text("title") ?? id, Text("system"), Text("systemVersion"),
                    FoundryJoinData.PlainText(Text("description")), FoundryJoinData.Date(Text("nextSession")),
                    FoundryJoinData.Date(Text("lastPlayed")), Text("background"));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
