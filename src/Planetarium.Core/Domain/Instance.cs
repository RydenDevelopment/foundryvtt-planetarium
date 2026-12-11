namespace Planetarium.Core.Domain;

/// <summary>A Foundry VTT instance (UI term: System).</summary>
public class Instance
{
    public int Id { get; set; }

    /// <summary>Display name, e.g. "Rime of the Frostmaiden".</summary>
    public required string Name { get; set; }

    /// <summary>Docker container/service name, e.g. "frostmaiden". Unique.</summary>
    public required string ServiceName { get; set; }

    /// <summary>Public hostname, e.g. "frostmaiden.example.com".</summary>
    public string? Hostname { get; set; }

    /// <summary>Pinned Foundry version, e.g. "14.371". Planetarium creates the container from it.</summary>
    public required string FoundryVersion { get; set; }

    public InstanceMode Mode { get; set; } = InstanceMode.Dedicated;

    /// <summary>The licence assigned to this instance, if any. A licence may be shared (the UI warns).</summary>
    public int? LicenceId { get; set; }

    /// <summary>Name of the secret that holds Foundry's admin key, if any.</summary>
    public string? AdminKeySecret { get; set; }

    /// <summary>The world the instance launches on startup. Always one of its own worlds (composite key).</summary>
    public int? LaunchWorldId { get; set; }

    public DateTime CreatedUtc { get; set; }

    /// <summary>When the system was archived (its server stopped, kept for later). Null = in use.</summary>
    public DateTime? ArchivedUtc { get; set; }

    public Licence? Licence { get; set; }

    public World? LaunchWorld { get; set; }

    public List<World> Worlds { get; set; } = [];
}
