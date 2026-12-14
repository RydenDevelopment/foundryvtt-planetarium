namespace Planetarium.Core.Instances;

/// <summary>Lists the worlds on a Foundry server, running or not.</summary>
public interface IWorldSource
{
    /// <summary>
    /// The server's worlds, by title. Null if they couldn't be read (so callers don't take "none" for
    /// "all deleted"). Never throws.
    /// </summary>
    Task<IReadOnlyList<FoundWorld>?> ListAsync(string serviceName, CancellationToken ct = default);
}

/// <summary>A world as its world.json describes it.</summary>
/// <param name="FoundryId">The folder name under Data/worlds.</param>
/// <param name="Description">Plain text (Foundry stores HTML), or null if empty.</param>
/// <param name="BackgroundPath">The join page's background image, relative to the server, or null.</param>
public sealed record FoundWorld(
    string FoundryId,
    string Title,
    string? GameSystem,
    string? GameSystemVersion,
    string? Description,
    DateTimeOffset? NextSession,
    DateTimeOffset? LastPlayed,
    string? BackgroundPath);
