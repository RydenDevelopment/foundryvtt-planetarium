using Docker.DotNet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Planetarium.Core.Instances;

namespace Planetarium.Docker;

public static class DependencyInjection
{
    /// <summary>Registers Docker access (section "Docker", or DOCKER_HOST), discovery and the instance controller.</summary>
    public static IServiceCollection AddPlanetariumDocker(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DockerOptions>(configuration.GetSection(DockerOptions.SectionName));
        services.AddSingleton<IDockerClient>(sp =>
            new DockerClientBuilder()
                .WithEndpoint(sp.GetRequiredService<IOptions<DockerOptions>>().Value.ResolveHost())
                .Build());

        services.AddHttpClient(FoundryJoinData.HttpClientName, (sp, http) =>
                http.Timeout = sp.GetRequiredService<IOptions<DockerOptions>>().Value.StatusTimeout)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });
        services.AddSingleton<FoundryJoinData>();
        services.AddHttpClient<FoundryStatusClient>((sp, http) =>
            http.Timeout = sp.GetRequiredService<IOptions<DockerOptions>>().Value.StatusTimeout);
        services.AddSingleton<IFoundryDiscovery, DockerFoundryDiscovery>();
        services.AddSingleton<IInstanceController, DockerController>();
        services.AddSingleton<IWorldSource, DockerWorldSource>();

        // Creating servers. The foundryvtt.com login (IFoundryCredentials) comes from the Vault, registered
        // by AddPlanetariumData.
        services.Configure<FoundryOptions>(configuration.GetSection(FoundryOptions.SectionName));
        services.AddHttpClient<IFoundryVersions, DockerHubFoundryVersions>(http => http.Timeout = TimeSpan.FromSeconds(10));
        services.AddHttpClient<IFoundryAccountCheck, FoundryAccountCheck>(http =>
            {
                http.Timeout = TimeSpan.FromSeconds(20);
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Planetarium");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });
        services.AddSingleton<IInstanceProvisioner, DockerProvisioner>();
        return services;
    }
}
