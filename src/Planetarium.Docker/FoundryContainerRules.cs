namespace Planetarium.Docker;

/// <summary>The rules for recognising and reading a Foundry container. Pure functions, so they are easy to test.</summary>
public static class FoundryContainerRules
{
    public const string FoundryImage = "felddy/foundryvtt";
    public const string ManagedLabel = "planetarium.managed";

    /// <summary>On containers and volumes Planetarium created: the server they belong to.</summary>
    public const string InstanceLabel = "planetarium.instance";
    public const string VersionLabel = "planetarium.foundry-version";

    /// <summary>On Planetarium's short-lived helper containers (e.g. reading worlds). Never a Foundry server.</summary>
    public const string HelperLabel = "planetarium.helper";

    /// <summary>The only environment variables Planetarium reads. Others (such as passwords) are never read.</summary>
    public static readonly IReadOnlyList<string> ReadEnvironment = ["FOUNDRY_HOSTNAME", "FOUNDRY_WORLD"];

    /// <summary>
    /// A Foundry container: from the felddy/foundryvtt image, or labelled planetarium.managed=true.
    /// Planetarium's own helpers use the Foundry image too, but aren't servers.
    /// </summary>
    public static bool IsFoundry(string image, IDictionary<string, string>? labels) =>
        !(labels?.ContainsKey(HelperLabel) ?? false)
        && (IsManaged(labels) || ImageName(image).Equals(FoundryImage, StringComparison.OrdinalIgnoreCase));

    public static bool IsManaged(IDictionary<string, string>? labels) =>
        labels is not null && labels.TryGetValue(ManagedLabel, out var value)
        && value.Equals("true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The version label if set; otherwise the tag of the felddy/foundryvtt image ("14.371"), unless it is
    /// "latest" or missing. Another image's tag says nothing about Foundry, so it is never used.
    /// </summary>
    public static string? Version(string image, IDictionary<string, string>? labels)
    {
        if (labels is not null && labels.TryGetValue(VersionLabel, out var label) && !string.IsNullOrWhiteSpace(label))
        {
            return label;
        }

        if (!ImageName(image).Equals(FoundryImage, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var tag = ImageTag(image);
        return tag is null || tag.Equals("latest", StringComparison.OrdinalIgnoreCase) ? null : tag;
    }

    /// <summary>One value from Docker's "KEY=value" environment list, or null.</summary>
    public static string? EnvironmentValue(IEnumerable<string>? environment, string key)
    {
        var prefix = key + "=";
        var entry = environment?.FirstOrDefault(e => e.StartsWith(prefix, StringComparison.Ordinal));
        var value = entry?[prefix.Length..];
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>The hostname, unless it only works on the server itself (localhost, 127.0.0.1): those aren't a public address.</summary>
    public static string? PublicHostname(string? hostname) =>
        hostname is null or "localhost" or "127.0.0.1" or "::1" ? null : hostname;

    /// <summary>"docker.io/felddy/foundryvtt:14.371" becomes "felddy/foundryvtt".</summary>
    public static string ImageName(string image)
    {
        var name = image.Split('@')[0];
        var lastSlash = name.LastIndexOf('/');
        var colon = name.LastIndexOf(':');
        if (colon > lastSlash)
        {
            name = name[..colon];
        }

        return name.StartsWith("docker.io/", StringComparison.OrdinalIgnoreCase) ? name["docker.io/".Length..] : name;
    }

    private static string? ImageTag(string image)
    {
        var name = image.Split('@')[0];
        var colon = name.LastIndexOf(':');
        return colon > name.LastIndexOf('/') ? name[(colon + 1)..] : null;
    }
}
