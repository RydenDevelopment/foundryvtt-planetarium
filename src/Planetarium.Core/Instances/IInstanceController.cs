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
}
