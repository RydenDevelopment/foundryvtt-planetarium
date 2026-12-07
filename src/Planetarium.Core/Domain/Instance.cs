namespace Planetarium.Core.Domain;

/// <summary>A Foundry VTT instance (UI term: System).</summary>
public class Instance
{
    public int Id { get; set; }

    /// <summary>Display name, e.g. "Rime of the Frostmaiden".</summary>
    public required string Name { get; set; }

    /// <summary>Docker Compose service name, e.g. "frostmaiden". Unique.</summary>
    public required string ServiceName { get; set; }

    /// <summary>Public hostname, e.g. "frostmaiden.example.com".</summary>
    public string? Hostname { get; set; }

    /// <summary>Pinned Foundry version, e.g. "13.348".</summary>
    public string? FoundryVersion { get; set; }

    public InstanceMode Mode { get; set; } = InstanceMode.Dedicated;

    public DateTime CreatedUtc { get; set; }

    public List<World> Worlds { get; set; } = [];
}
