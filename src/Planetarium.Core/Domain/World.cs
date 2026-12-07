namespace Planetarium.Core.Domain;

/// <summary>A Foundry world inside an instance.</summary>
public class World
{
    public int Id { get; set; }

    public int InstanceId { get; set; }

    /// <summary>Foundry's world id (the folder name under Data/worlds).</summary>
    public required string FoundryId { get; set; }

    public required string Title { get; set; }

    /// <summary>Game system id from world.json, e.g. "dnd5e".</summary>
    public string? GameSystem { get; set; }

    /// <summary>True for the world the instance launches on startup.</summary>
    public bool IsActive { get; set; }

    public DateTime? LastPlayedUtc { get; set; }

    public Instance? Instance { get; set; }
}
