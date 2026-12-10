using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

public interface IWorldRepository
{
    /// <summary>The instance's worlds: existing ones first, then archived ones, each by title.</summary>
    Task<IReadOnlyList<World>> GetByInstanceAsync(int instanceId, CancellationToken ct = default);

    Task<World?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Inserts the world and sets its <see cref="World.Id"/>.</summary>
    Task<World> AddAsync(World world, CancellationToken ct = default);

    /// <returns>False if no world with that id exists.</returns>
    Task<bool> UpdateAsync(World world, CancellationToken ct = default);

    /// <summary>Deletes the world. If it is its instance's launch world, that is cleared first.</summary>
    /// <returns>False if no world with that id exists.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
