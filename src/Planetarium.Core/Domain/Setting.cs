namespace Planetarium.Core.Domain;

/// <summary>One application setting, stored as text and converted by the app.</summary>
public class Setting
{
    /// <summary>Unique name, e.g. "backups.default_destination".</summary>
    public required string Name { get; set; }

    public required string Value { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
