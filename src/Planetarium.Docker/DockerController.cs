using Docker.DotNet;
using Docker.DotNet.Models;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>Starts, stops and restarts Foundry containers through the Docker API.</summary>
public sealed class DockerController(IDockerClient docker) : IInstanceController
{
    /// <summary>Foundry gets this long to save and shut down before Docker kills it.</summary>
    private const uint StopTimeoutSeconds = 30;

    public Task StartAsync(string serviceName, CancellationToken ct = default) =>
        docker.Containers.StartContainerAsync(serviceName, new ContainerStartParameters(), ct);

    public Task StopAsync(string serviceName, CancellationToken ct = default) =>
        docker.Containers.StopContainerAsync(serviceName,
            new ContainerStopParameters { WaitBeforeKillSeconds = StopTimeoutSeconds }, ct);

    public Task RestartAsync(string serviceName, CancellationToken ct = default) =>
        docker.Containers.RestartContainerAsync(serviceName,
            new ContainerRestartParameters { WaitBeforeKillSeconds = StopTimeoutSeconds }, ct);

    public async Task DeleteAsync(string serviceName, CancellationToken ct = default)
    {
        var container = await docker.Containers.InspectContainerAsync(serviceName, ct);
        if (!FoundryContainerRules.IsManaged(container.Config?.Labels))
        {
            throw new InvalidOperationException("This server isn't managed by Planetarium, so Planetarium won't delete it.");
        }

        // Only volumes Planetarium made for this server: never a shared or hand-made one.
        var volumes = (container.Mounts ?? [])
            .Where(m => m.Type == "volume" && !string.IsNullOrEmpty(m.Name))
            .Select(m => m.Name!)
            .ToList();

        await docker.Containers.RemoveContainerAsync(container.ID, new ContainerRemoveParameters { Force = true }, ct);

        foreach (var name in volumes)
        {
            var volume = await docker.Volumes.InspectAsync(name, ct);
            if (volume.Labels is not null
                && volume.Labels.TryGetValue(FoundryContainerRules.InstanceLabel, out var owner)
                && owner == serviceName)
            {
                await docker.Volumes.RemoveAsync(name, force: false, ct);
            }
        }
    }
}
