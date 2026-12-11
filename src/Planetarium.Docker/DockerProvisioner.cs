using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

/// <summary>
/// Creates Foundry servers through the Docker API, with the same settings as the hand-written test
/// stack (deploy/testing/compose.yaml): felddy image, own data volume, stable hostname, the foundry
/// network, telemetry off, one cached download, and the Planetarium labels.
/// </summary>
public sealed class DockerProvisioner(
    IDockerClient docker,
    IOptions<DockerOptions> dockerOptions,
    IOptions<FoundryOptions> foundryOptions) : IInstanceProvisioner
{
    /// <summary>How many ports to try when something outside Docker holds one.</summary>
    private const int PortAttempts = 20;

    public async Task<NewServer> CreateAsync(NewServerRequest request, IProgress<string> progress, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.ReleaseUrl) && !request.Credentials.CanDownload)
        {
            throw new ProvisioningException("No foundryvtt.com login is set up, so Foundry can't be downloaded. Paste a timed download URL instead.");
        }

        var serviceName = await NewServiceNameAsync(ct);

        progress.Report($"Getting the Foundry {request.Version} image (the first time can take a few minutes)…");
        await PullAsync(request.Version, ct);

        progress.Report("Creating the data volume…");
        var volume = $"{serviceName}-data";
        await docker.Volumes.CreateAsync(new VolumesCreateParameters
        {
            Name = volume,
            Labels = Labels(serviceName, request.Version),
        }, ct);

        try
        {
            return await StartOnFreePortAsync(serviceName, volume, request, progress, ct);
        }
        catch
        {
            // Leave nothing half-made: the volume is new and empty.
            await docker.Volumes.RemoveAsync(volume, force: false, CancellationToken.None);
            throw;
        }
    }

    private async Task<NewServer> StartOnFreePortAsync(
        string serviceName, string volume, NewServerRequest request, IProgress<string> progress, CancellationToken ct)
    {
        var port = await FirstFreePortAsync(ct);
        for (var attempt = 0; attempt < PortAttempts; attempt++, port++)
        {
            progress.Report($"Starting the server on port {port}…");
            var id = (await docker.Containers.CreateContainerAsync(Container(serviceName, volume, port, request), ct)).ID;
            try
            {
                await docker.Containers.StartContainerAsync(id, new ContainerStartParameters(), ct);
                progress.Report("Started. Foundry downloads and installs itself now (about a minute).");
                return new NewServer(serviceName, port);
            }
            catch (DockerApiException ex) when (IsPortTaken(ex))
            {
                // Taken by something Docker doesn't know about: drop this new, never-started container and try the next port.
                await docker.Containers.RemoveContainerAsync(id, new ContainerRemoveParameters(), ct);
            }
        }

        throw new ProvisioningException($"No free port found from {port - PortAttempts} to {port - 1}.");
    }

    private CreateContainerParameters Container(string serviceName, string volume, int port, NewServerRequest request)
    {
        var foundryPort = $"{dockerOptions.Value.FoundryPort}/tcp";
        return new CreateContainerParameters
        {
            Name = serviceName,
            // Stable hostname: Foundry binds the licence to it.
            Hostname = serviceName,
            Image = $"{FoundryContainerRules.FoundryImage}:{request.Version}",
            Env = Environment(request),
            Labels = Labels(serviceName, request.Version),
            ExposedPorts = new Dictionary<string, EmptyStruct> { [foundryPort] = default },
            HostConfig = new HostConfig
            {
                // All addresses, so the server can be opened from the local network.
                PortBindings = new Dictionary<string, IList<PortBinding>>
                {
                    [foundryPort] = [new PortBinding { HostPort = port.ToString() }],
                },
                Binds = [$"{volume}:/data"],
                NetworkMode = dockerOptions.Value.FoundryNetwork,
                RestartPolicy = new RestartPolicy { Name = RestartPolicyKind.UnlessStopped },
            },
        };
    }

    /// <summary>The felddy image's settings. Values the user didn't set are left out, never made up.</summary>
    private List<string> Environment(NewServerRequest request)
    {
        var env = new List<string>
        {
            $"TZ={foundryOptions.Value.TimeZone}",
            "FOUNDRY_TELEMETRY=false",
            "CONTAINER_CACHE_SIZE=1",
        };

        if (!string.IsNullOrWhiteSpace(request.Hostname))
        {
            // Players reach it through the Cloudflare tunnel over HTTPS.
            env.Add($"FOUNDRY_HOSTNAME={request.Hostname}");
            env.Add("FOUNDRY_PROXY_SSL=true");
            env.Add("FOUNDRY_PROXY_PORT=443");
        }

        if (!string.IsNullOrWhiteSpace(request.ReleaseUrl))
        {
            env.Add($"FOUNDRY_RELEASE_URL={request.ReleaseUrl}");
        }
        else
        {
            env.Add($"FOUNDRY_USERNAME={request.Credentials.Username}");
            env.Add($"FOUNDRY_PASSWORD={request.Credentials.Password}");
        }

        if (!string.IsNullOrWhiteSpace(request.Credentials.LicenceKey))
        {
            env.Add($"FOUNDRY_LICENSE_KEY={request.Credentials.LicenceKey}");
        }

        if (!string.IsNullOrWhiteSpace(request.Credentials.AdminKey))
        {
            env.Add($"FOUNDRY_ADMIN_KEY={request.Credentials.AdminKey}");
        }

        return env;
    }

    private static Dictionary<string, string> Labels(string serviceName, string version) => new()
    {
        [FoundryContainerRules.ManagedLabel] = "true",
        [FoundryContainerRules.InstanceLabel] = serviceName,
        [FoundryContainerRules.VersionLabel] = version,
    };

    private async Task PullAsync(string version, CancellationToken ct)
    {
        try
        {
            await docker.Images.CreateImageAsync(
                new ImagesCreateParameters { FromImage = FoundryContainerRules.FoundryImage, Tag = version },
                authConfig: null, new Progress<JSONMessage>(), ct);
        }
        catch (DockerApiException ex)
        {
            throw new ProvisioningException($"Couldn't get the image for Foundry {version}. Is that a published version?", ex);
        }
    }

    /// <summary>A generic, unused container name such as "foundry-3f9a2c". The user never sees it.</summary>
    private async Task<string> NewServiceNameAsync(CancellationToken ct)
    {
        var existing = (await docker.Containers.ListContainersAsync(new ContainersListParameters { All = true }, ct))
            .SelectMany(c => c.Names ?? []).Select(n => n.TrimStart('/')).ToHashSet();
        string name;
        do
        {
            name = $"foundry-{Guid.NewGuid().ToString("N")[..6]}";
        }
        while (existing.Contains(name));

        return name;
    }

    /// <summary>The first port from Foundry:FirstPort that no container publishes.</summary>
    private async Task<int> FirstFreePortAsync(CancellationToken ct)
    {
        var used = (await docker.Containers.ListContainersAsync(new ContainersListParameters { All = true }, ct))
            .SelectMany(c => c.Ports ?? []).Where(p => p.PublicPort is > 0).Select(p => (int)p.PublicPort!.Value).ToHashSet();
        var port = foundryOptions.Value.FirstPort;
        while (used.Contains(port))
        {
            port++;
        }

        return port;
    }

    private static bool IsPortTaken(DockerApiException ex) =>
        ex.ResponseBody is { } body
        && (body.Contains("address already in use", StringComparison.OrdinalIgnoreCase)
            || body.Contains("port is already allocated", StringComparison.OrdinalIgnoreCase));
}
