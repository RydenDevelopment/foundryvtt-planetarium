using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

/// <summary>Worlds: the shared CRUD plus listing an instance's worlds.</summary>
public interface IWorldRepository : IRepository<World, int>
{
    /// <summary>The instance's worlds: existing ones first, then archived ones, each by title.</summary>
    Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default);

    // DeleteAsync first clears the world as its instance's launch world, if it is one.
}
