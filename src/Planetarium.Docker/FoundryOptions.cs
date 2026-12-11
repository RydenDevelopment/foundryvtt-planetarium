namespace Planetarium.Docker;

/// <summary>Settings for creating Foundry servers. Section "Foundry".</summary>
public sealed class FoundryOptions
{
    public const string SectionName = "Foundry";

    /// <summary>Version preselected in the create form, e.g. "14.371" (the test stack's FOUNDRY_IMAGE_TAG).</summary>
    public string? DefaultVersion { get; set; }

    /// <summary>Temporary: path to a felddy-style secrets JSON file with the login, licence and admin key.</summary>
    public string? CredentialsFile { get; set; }

    /// <summary>First host port tried for a new server; the next free one is used.</summary>
    public int FirstPort { get; set; } = 30000;

    /// <summary>Time zone passed to new servers.</summary>
    public string TimeZone { get; set; } = Environment.GetEnvironmentVariable("TZ") ?? "UTC";
}
