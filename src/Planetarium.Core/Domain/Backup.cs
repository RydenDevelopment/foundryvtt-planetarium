namespace Planetarium.Core.Domain;

/// <summary>A backup file that was made. Outlives the instance, world and job it came from.</summary>
public class Backup
{
    public int Id { get; set; }

    /// <summary>Null after the instance is deleted.</summary>
    public int? InstanceId { get; set; }

    /// <summary>Null for a whole-instance backup, or after the world is deleted.</summary>
    public int? WorldId { get; set; }

    public int? JobId { get; set; }

    /// <summary>The instance's name when the backup was made.</summary>
    public required string InstanceName { get; set; }

    /// <summary>The world's title when the backup was made; null for a whole-instance backup.</summary>
    public string? WorldTitle { get; set; }

    /// <summary>The Foundry version the backup was taken from; a restore checks it.</summary>
    public required string FoundryVersion { get; set; }

    public string? Notes { get; set; }

    public required string FileName { get; set; }

    public long SizeBytes { get; set; }

    /// <summary>SHA-256 of the file as 64 hex characters, to verify copies.</summary>
    public required string Sha256 { get; set; }

    public DateTime CreatedUtc { get; set; }

    public List<BackupCopy> Copies { get; set; } = [];
}

/// <summary>One copy of a backup on one destination (junction between backups and destinations).</summary>
public class BackupCopy
{
    public int BackupId { get; set; }

    public int DestinationId { get; set; }

    /// <summary>Where the copy is on that destination.</summary>
    public required string Path { get; set; }

    public CopyStatus Status { get; set; } = CopyStatus.Pending;

    public DateTime? CopiedUtc { get; set; }

    public DateTime? VerifiedUtc { get; set; }
}

public enum CopyStatus { Pending, Copied, Verified, Failed }
