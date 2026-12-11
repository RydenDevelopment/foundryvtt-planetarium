namespace Planetarium.Core.Instances;

/// <summary>
/// Starts and stops Foundry instances. DockerController comes first;
/// NativeProcessController (native Windows installs) later.
/// </summary>
public interface IInstanceController
{
    Task StartAsync(string serviceName, CancellationToken ct = default);

    Task StopAsync(string serviceName, CancellationToken ct = default);

    Task RestartAsync(string serviceName, CancellationToken ct = default);

    /// <summary>
    /// Permanently removes a server Planetarium created: the container and its data (worlds, modules,
    /// settings). Cannot be undone. Throws <see cref="InvalidOperationException"/> for a server
    /// Planetarium didn't create; those belong to their own compose file.
    /// </summary>
    Task DeleteAsync(string serviceName, CancellationToken ct = default);
}
