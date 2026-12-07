using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

public interface IWorldRepository
{
    Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default);

    Task<World?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Inserts the world and sets its <see cref="World.Id"/>.</summary>
    Task<World> AddAsync(World world, CancellationToken ct = default);

    /// <returns>False if no world with that id exists.</returns>
    Task<bool> UpdateAsync(World world, CancellationToken ct = default);

    /// <returns>False if no world with that id exists.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);

    /// <summary>Makes one world the active world of its instance and clears the flag on the others.</summary>
    /// <returns>False if no world with that id exists.</returns>
    Task<bool> SetActiveAsync(int worldId, CancellationToken ct = default);
}
