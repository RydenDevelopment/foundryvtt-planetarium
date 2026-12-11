using Planetarium.Core.Domain;
using Planetarium.Core.Instances;
using Planetarium.Core.Repositories;

namespace Planetarium.Web.Services;

/// <summary>
/// Keeps a system's rows in <c>worlds</c> in step with the worlds on its server: new ones are added,
/// titles updated, missing ones archived (and brought back if they return). Only identity and title
/// are stored; the rest of what was read is handed back for display.
/// </summary>
public sealed class WorldScanner(IWorldSource source, IWorldRepository worlds)
{
    /// <summary>The worlds found, or null if the server couldn't be read; then nothing is changed.</summary>
    public async Task<IReadOnlyList<FoundWorld>?> ScanAsync(int instanceId, string serviceName, CancellationToken ct = default)
    {
        var found = await source.ListAsync(serviceName, ct);
        if (found is null)
        {
            return null;
        }

        var stored = (await worlds.GetByInstanceAsync(instanceId, ct)).ToDictionary(w => w.FoundryId);
        foreach (var world in found)
        {
            if (!stored.Remove(world.FoundryId, out var row))
            {
                await worlds.AddAsync(new World { InstanceId = instanceId, FoundryId = world.FoundryId, Title = world.Title }, ct);
            }
            else if (row.Title != world.Title || row.ArchivedUtc is not null)
            {
                row.Title = world.Title;
                row.ArchivedUtc = null;
                await worlds.UpdateAsync(row, ct);
            }
        }

        // Left over: in the database, no longer on the server.
        foreach (var gone in stored.Values.Where(w => w.ArchivedUtc is null))
        {
            gone.ArchivedUtc = DateTime.UtcNow;
            await worlds.UpdateAsync(gone, ct);
        }

        return found;
    }
}
