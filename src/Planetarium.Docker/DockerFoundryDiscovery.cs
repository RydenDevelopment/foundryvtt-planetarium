using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>Finds Foundry containers through the Docker API and asks the running ones for their status.</summary>
public sealed class DockerFoundryDiscovery(
    IDockerClient docker,
    FoundryStatusClient statusClient,
    IOptions<DockerOptions> options) : IFoundryDiscovery
{
    public async Task<IReadOnlyList<FoundryContainer>> FindAsync(CancellationToken ct = default)
    {
        var containers = await docker.Containers.ListContainersAsync(new ContainersListParameters { All = true }, ct);
        var foundry = containers.Where(c => FoundryContainerRules.IsFoundry(c.Image, c.Labels)).ToList();

        // Inspect and ask for status in parallel: one slow container shouldn't hold up the page.
        var results = await Task.WhenAll(foundry.Select(c => DescribeAsync(c, ct)));
        return results.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private async Task<FoundryContainer> DescribeAsync(ContainerListResponse container, CancellationToken ct)
    {
        var name = container.Names?.FirstOrDefault()?.TrimStart('/') ?? container.ID[..12];
        var inspect = await docker.Containers.InspectContainerAsync(container.ID, ct);
        var environment = inspect.Config?.Env;
        var state = container.State switch
        {
            "running" => ContainerState.Running,
            "exited" or "created" or "dead" => ContainerState.Stopped,
            _ => ContainerState.Other,
        };

        FoundryStatus? status = null;
        if (state == ContainerState.Running)
        {
            status = await statusClient.GetAsync(StatusAddresses(container, name), ct);
        }

        return new FoundryContainer(
            container.ID,
            name,
            container.Image,
            FoundryContainerRules.Version(container.Image, container.Labels),
            state,
            container.Status,
            FoundryContainerRules.PublicHostname(FoundryContainerRules.EnvironmentValue(environment, "FOUNDRY_HOSTNAME")),
            FoundryContainerRules.EnvironmentValue(environment, "FOUNDRY_WORLD"),
            FoundryContainerRules.IsManaged(container.Labels),
            PublishedPort(container),
            status);
    }

    private int? PublishedPort(ContainerListResponse container) =>
        container.Ports?.FirstOrDefault(p => p.PrivatePort == options.Value.FoundryPort && p.PublicPort > 0)?.PublicPort;

    /// <summary>
    /// Where Foundry may answer: by container name on the shared network (Planetarium in Docker),
    /// then on a port published to this machine (Planetarium run with dotnet run during development).
    /// </summary>
    private IEnumerable<Uri> StatusAddresses(ContainerListResponse container, string name)
    {
        var settings = options.Value;
        if (container.NetworkSettings?.Networks?.ContainsKey(settings.FoundryNetwork) == true)
        {
            yield return new Uri($"http://{name}:{settings.FoundryPort}/");
        }

        var published = container.Ports?.FirstOrDefault(p => p.PrivatePort == settings.FoundryPort && p.PublicPort > 0);
        if (published is not null)
        {
            yield return new Uri($"http://127.0.0.1:{published.PublicPort}/");
        }
    }
}
