namespace Planetarium.Core.Instances;

/// <summary>The Foundry versions a new server can be created with.</summary>
public interface IFoundryVersions
{
    /// <summary>Published versions, newest first. Empty if the source can't be reached.</summary>
    Task<IReadOnlyList<string>> GetPublishedAsync(CancellationToken ct = default);
}
