using Planetarium.Docker;

namespace Planetarium.Docker.Tests;

/// <summary>How Planetarium recognises Foundry containers and reads them, without Docker.</summary>
public class FoundryContainerRulesTests
{
    private static Dictionary<string, string> Labels(params (string Key, string Value)[] labels) =>
        labels.ToDictionary(l => l.Key, l => l.Value);

    [Theory]
    [InlineData("felddy/foundryvtt:14.371", true)]
    [InlineData("docker.io/felddy/foundryvtt:14.371", true)]
    [InlineData("felddy/foundryvtt", true)]
    [InlineData("felddy/foundryvtt@sha256:abc", true)]
    [InlineData("busybox:1.37", false)]
    [InlineData("someone/foundryvtt-fork:1", false)]
    public void Foundry_image_is_recognised_without_a_label(string image, bool expected) =>
        Assert.Equal(expected, FoundryContainerRules.IsFoundry(image, null));

    [Fact]
    public void Any_image_with_the_managed_label_is_recognised()
    {
        Assert.True(FoundryContainerRules.IsFoundry("busybox:1.37", Labels(("planetarium.managed", "true"))));
        Assert.False(FoundryContainerRules.IsFoundry("busybox:1.37", Labels(("planetarium.managed", "false"))));
        Assert.False(FoundryContainerRules.IsFoundry("felddy/foundryvtt:14.371", Labels(("planetarium.helper", "worlds"))));
    }

    [Theory]
    [InlineData("felddy/foundryvtt:14.371", "14.371")]
    [InlineData("felddy/foundryvtt:latest", null)]
    [InlineData("felddy/foundryvtt", null)]
    [InlineData("busybox:1.37", null)] // another image's tag is not a Foundry version
    public void Version_comes_from_the_Foundry_image_tag(string image, string? expected) =>
        Assert.Equal(expected, FoundryContainerRules.Version(image, null));

    [Fact]
    public void The_version_label_wins_over_the_image()
    {
        var labels = Labels(("planetarium.foundry-version", "14.360"));

        Assert.Equal("14.360", FoundryContainerRules.Version("felddy/foundryvtt:14.371", labels));
        Assert.Equal("14.360", FoundryContainerRules.Version("busybox:1.37", labels));
    }

    [Fact]
    public void Only_the_asked_environment_value_is_read()
    {
        string[] environment = ["FOUNDRY_PASSWORD=secret", "FOUNDRY_HOSTNAME=dev.example.com", "FOUNDRY_WORLD="];

        Assert.Equal("dev.example.com", FoundryContainerRules.EnvironmentValue(environment, "FOUNDRY_HOSTNAME"));
        Assert.Null(FoundryContainerRules.EnvironmentValue(environment, "FOUNDRY_WORLD"));
        Assert.Null(FoundryContainerRules.EnvironmentValue(null, "FOUNDRY_HOSTNAME"));
    }

    [Theory]
    [InlineData("dev.example.com", "dev.example.com")]
    [InlineData("localhost", null)]
    [InlineData("127.0.0.1", null)]
    [InlineData(null, null)]
    public void Localhost_is_not_a_public_hostname(string? hostname, string? expected) =>
        Assert.Equal(expected, FoundryContainerRules.PublicHostname(hostname));
}

public class DockerHubFoundryVersionsTests
{
    [Fact]
    public void Only_plain_versions_are_kept_newest_first()
    {
        string[] tags = ["latest", "release", "14", "14.371.0", "13.351", "14.371", "sha-f85ddd9", "14.360", "12.343", "14.371"];

        Assert.Equal(["14.371", "14.360", "13.351", "12.343"], DockerHubFoundryVersions.Filter(tags));
    }
}
