namespace Planetarium.Core.Domain;

/// <summary>A Foundry licence. The key itself is stored encrypted in <see cref="Secret"/>.</summary>
public class Licence
{
    public int Id { get; set; }

    /// <summary>Unique label, e.g. "Main licence".</summary>
    public required string Label { get; set; }

    /// <summary>Name of the secret that holds the licence key.</summary>
    public required string KeySecret { get; set; }

    public DateTime CreatedUtc { get; set; }
}
