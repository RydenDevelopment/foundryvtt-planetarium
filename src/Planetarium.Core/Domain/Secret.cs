namespace Planetarium.Core.Domain;

/// <summary>An encrypted value (licence key, admin key, credentials, token), looked up by name.</summary>
public class Secret
{
    /// <summary>Unique name, e.g. "licence/1/key".</summary>
    public required string Name { get; set; }

    /// <summary>The value, encrypted by the app. Never stored in plain text.</summary>
    public required string ValueEncrypted { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
