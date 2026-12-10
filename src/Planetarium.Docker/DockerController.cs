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
}
