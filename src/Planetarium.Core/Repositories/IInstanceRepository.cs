using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

public interface IInstanceRepository
{
    Task<IReadOnlyList<Instance>> GetAllAsync(CancellationToken ct = default);

    Task<Instance?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default);

    /// <summary>Inserts the instance and sets its <see cref="Instance.Id"/>.</summary>
    Task<Instance> AddAsync(Instance instance, CancellationToken ct = default);

    /// <returns>False if no instance with that id exists.</returns>
    Task<bool> UpdateAsync(Instance instance, CancellationToken ct = default);

    /// <summary>Deletes the instance and its worlds.</summary>
    /// <returns>False if no instance with that id exists.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
