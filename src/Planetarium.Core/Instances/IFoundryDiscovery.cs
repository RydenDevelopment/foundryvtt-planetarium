namespace Planetarium.Core.Instances;

/// <summary>Finds the Foundry containers on this Docker host and asks the running ones how they are.</summary>
public interface IFoundryDiscovery
{
    Task<IReadOnlyList<FoundryContainer>> FindAsync(CancellationToken ct = default);
}

/// <summary>
/// A Foundry container as Docker and Foundry report it right now. Nothing here is stored;
/// it is matched to a registered instance by <see cref="Name"/> (= the instance's service name).
/// </summary>
/// <param name="Name">Container name, e.g. "foundry-dev".</param>
/// <param name="Image">Image reference, e.g. "felddy/foundryvtt:14.371".</param>
/// <param name="ImageVersion">The Foundry version from the image tag or the planetarium.foundry-version label.</param>
/// <param name="StateText">Docker's own description, e.g. "Up 3 hours" or "Exited (0) 2 days ago".</param>
/// <param name="Hostname">The container's FOUNDRY_HOSTNAME, if set.</param>
/// <param name="LaunchWorld">The container's FOUNDRY_WORLD (the world it launches on start), if set.</param>
/// <param name="IsManaged">True if it carries the planetarium.managed label (created by Planetarium).</param>
/// <param name="PublishedPort">The port on the Docker host that leads to Foundry, if one is published.</param>
/// <param name="Status">What Foundry itself reports; null if the container isn't running.</param>
public sealed record FoundryContainer(
    string Id,
    string Name,
    string Image,
    string? ImageVersion,
    ContainerState State,
    string StateText,
    string? Hostname,
    string? LaunchWorld,
    bool IsManaged,
    int? PublishedPort,
    FoundryStatus? Status)
{
    /// <summary>The Foundry version: what Foundry reports if it answers, else the image's. Null if neither is known.</summary>
    public string? Version => Status?.Version ?? ImageVersion;
}

public enum ContainerState
{
    Running,
    Stopped,
    /// <summary>Starting, restarting, paused or otherwise in between.</summary>
    Other,
}

/// <summary>Foundry's answer to GET /api/status, or <see cref="Unreachable"/> if it didn't answer.</summary>
/// <param name="WorldActive">True while a world is running (players can join).</param>
/// <param name="World">The running world's id (its folder name).</param>
/// <param name="GameSystem">The running world's game system, e.g. "dnd5e".</param>
/// <param name="Players">Players connected to the running world.</param>
/// <param name="Details">Details of the running world from its join page. Null if not read.</param>
public sealed record FoundryStatus(
    bool Reachable,
    bool WorldActive,
    string? Version,
    string? World,
    string? GameSystem,
    string? GameSystemVersion,
    int Players,
    WorldDetails? Details = null)
{
    /// <summary>User accounts in the running world, GM included. Null if not read.</summary>
    public int? UserAccounts => Details?.Users.Count;

    public static FoundryStatus Unreachable { get; } = new(false, false, null, null, null, null, 0);
}
