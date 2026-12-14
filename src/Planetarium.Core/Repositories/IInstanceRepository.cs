using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

/// <summary>Instances: the shared CRUD, pages sorted by name, plus lookups by service name and the search.</summary>
public interface IInstanceRepository : IRepository<Instance, int>
{
    Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default);

    /// <summary>
    /// The instance list: search by name, service name or hostname, sorted and paged, with each
    /// instance's licence, launch world and number of (not archived) worlds.
    /// </summary>
    Task<PagedResult<InstanceOverview>> SearchAsync(InstanceSearch search, CancellationToken ct = default);

    /// <summary>
    /// Adds a new system together with the keys made for it (a new admin-key secret, a new licence and its
    /// secret), in one transaction: if any insert fails, none of them is kept. Sets the new ids on the instance.
    /// </summary>
    Task<Instance> AddWithKeysAsync(Instance instance, NewSystemKeys keys, CancellationToken ct = default);

    // UpdateAsync also sets the licence and launch world. The database rejects a launch world
    // that belongs to another instance (composite foreign key).
    // DeleteAsync clears the launch world first; worlds, jobs and schedules then go with the
    // instance (ON DELETE CASCADE).
}
