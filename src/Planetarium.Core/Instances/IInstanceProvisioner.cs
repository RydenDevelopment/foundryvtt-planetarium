namespace Planetarium.Core.Instances;

/// <summary>Creates new Foundry servers. DockerProvisioner first.</summary>
public interface IInstanceProvisioner
{
    /// <summary>
    /// Creates and starts a Foundry server. Reports each step to <paramref name="progress"/>.
    /// Throws <see cref="ProvisioningException"/> with a message fit for the UI when it can't.
    /// </summary>
    Task<NewServer> CreateAsync(NewServerRequest request, IProgress<string> progress, CancellationToken ct = default);
}

/// <param name="Version">Foundry version, e.g. "14.371" (also the image tag).</param>
/// <param name="Hostname">Public hostname, if the server gets one.</param>
/// <param name="ReleaseUrl">A timed download URL from foundryvtt.com, used instead of the login.</param>
public sealed record NewServerRequest(
    string Version,
    string? Hostname,
    string? ReleaseUrl,
    FoundryCredentials Credentials);

/// <param name="ServiceName">The generated container name (internal).</param>
/// <param name="Port">The host port Foundry is published on.</param>
public sealed record NewServer(string ServiceName, int Port);

public sealed class ProvisioningException(string message, Exception? inner = null) : Exception(message, inner);
