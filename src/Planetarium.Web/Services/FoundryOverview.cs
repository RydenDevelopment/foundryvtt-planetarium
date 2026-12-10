using Planetarium.Core.Instances;
using Planetarium.Core.Repositories;

namespace Planetarium.Web.Services;

/// <summary>What Docker and Foundry report right now, matched against the registered systems.</summary>
/// <param name="Containers">Every Foundry container found. Empty if Docker can't be reached.</param>
/// <param name="Unregistered">Found containers that no system uses yet.</param>
/// <param name="DockerError">Why Docker couldn't be reached, or null.</param>
public sealed record LiveState(
    IReadOnlyList<FoundryContainer> Containers,
    IReadOnlyList<FoundryContainer> Unregistered,
    string? DockerError)
{
    public FoundryContainer? For(string serviceName) =>
        Containers.FirstOrDefault(c => c.Name.Equals(serviceName, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Reads the live state and keeps the stored Foundry versions in step with it: the version is never
/// typed in, it always comes from the container.
/// </summary>
public sealed class FoundryOverview(IFoundryDiscovery discovery, IInstanceRepository instances)
{
    public async Task<LiveState> LoadAsync(CancellationToken ct = default)
    {
        IReadOnlyList<FoundryContainer> containers;
        try
        {
            containers = await discovery.FindAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new LiveState([], [], ex.Message);
        }

        var unregistered = new List<FoundryContainer>();
        foreach (var container in containers)
        {
            var instance = await instances.GetByServiceNameAsync(container.Name, ct);
            if (instance is null)
            {
                unregistered.Add(container);
            }
            else if (container.Version is { } version && version != instance.FoundryVersion)
            {
                instance.FoundryVersion = version;
                await instances.UpdateAsync(instance, ct);
            }
        }

        return new LiveState(containers, unregistered, null);
    }
}
