namespace Planetarium.Core.Domain;

/// <summary>
/// A Foundry world on an instance. A reference row kept up to date by scanning: only the
/// stable identity is stored; game system, size and last played are read live from Foundry.
/// </summary>
public class World
{
    public int Id { get; set; }

    public int InstanceId { get; set; }

    /// <summary>Foundry's world id (the folder name under Data/worlds). Can't be changed in Foundry.</summary>
    public required string FoundryId { get; set; }

    /// <summary>The world's title; updated by each scan.</summary>
    public required string Title { get; set; }

    /// <summary>When a scan stopped finding the world. Null = the world exists.</summary>
    public DateTime? ArchivedUtc { get; set; }

    public Instance? Instance { get; set; }
}
