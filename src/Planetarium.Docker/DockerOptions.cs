namespace Planetarium.Docker;

/// <summary>How Planetarium reaches Docker and the Foundry containers. Section "Docker".</summary>
public sealed class DockerOptions
{
    public const string SectionName = "Docker";

    /// <summary>
    /// Docker API endpoint. Defaults to the DOCKER_HOST environment variable (the socket proxy,
    /// tcp://docker-proxy:2375, in the compose stack), else the local socket.
    /// </summary>
    public string? Host { get; set; }

    /// <summary>The network Planetarium shares with the Foundry containers.</summary>
    public string FoundryNetwork { get; set; } = "foundry";

    /// <summary>The port Foundry listens on inside its container.</summary>
    public int FoundryPort { get; set; } = 30000;

    /// <summary>How long to wait for a Foundry container's status before calling it unreachable.</summary>
    public TimeSpan StatusTimeout { get; set; } = TimeSpan.FromSeconds(2);

    public Uri ResolveHost() => new(
        Host ?? Environment.GetEnvironmentVariable("DOCKER_HOST") ?? "unix:///var/run/docker.sock");
}
