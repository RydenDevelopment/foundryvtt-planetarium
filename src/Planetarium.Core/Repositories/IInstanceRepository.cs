using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

public interface IInstanceRepository
{
    Task<IReadOnlyList<Instance>> GetAllAsync(CancellationToken ct = default);

    Task<Instance?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default);

    /// <summary>Inserts the instance and sets its <see cref="Instance.Id"/>.</summary>
    Task<Instance> AddAsync(Instance instance, CancellationToken ct = default);

    /// <summary>
    /// Updates the instance, including its licence and launch world. The database rejects a
    /// launch world that belongs to another instance.
    /// </summary>
    /// <returns>False if no instance with that id exists.</returns>
    Task<bool> UpdateAsync(Instance instance, CancellationToken ct = default);

    /// <summary>Deletes the instance; its worlds, jobs and schedules go with it (ON DELETE CASCADE).</summary>
    /// <returns>False if no instance with that id exists.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
