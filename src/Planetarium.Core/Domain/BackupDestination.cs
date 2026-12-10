namespace Planetarium.Core.Domain;

/// <summary>Where backups are stored: a local path or an rclone remote.</summary>
public class BackupDestination
{
    public int Id { get; set; }

    /// <summary>Unique name, e.g. "NAS".</summary>
    public required string Name { get; set; }

    public DestinationKind Kind { get; set; }

    /// <summary>A local path, or "remote:path" for rclone.</summary>
    public required string Location { get; set; }

    /// <summary>Name of the secret with the credentials, if the destination needs any.</summary>
    public string? CredentialsSecret { get; set; }

    public bool IsEnabled { get; set; } = true;
}

public enum DestinationKind { Local, Rclone }
