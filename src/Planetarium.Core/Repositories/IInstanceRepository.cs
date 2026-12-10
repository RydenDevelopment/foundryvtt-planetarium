using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

/// <summary>Instances: the shared CRUD, pages sorted by name, plus lookups by service name.</summary>
public interface IInstanceRepository : IRepository<Instance, int>
{
    Task<Instance?> GetByServiceNameAsync(string serviceName, CancellationToken ct = default);

    // UpdateAsync also sets the licence and launch world. The database rejects a launch world
    // that belongs to another instance (composite foreign key).
    // DeleteAsync clears the launch world first; worlds, jobs and schedules then go with the
    // instance (ON DELETE CASCADE).
}
