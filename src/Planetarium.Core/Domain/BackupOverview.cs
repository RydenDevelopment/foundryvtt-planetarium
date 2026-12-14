namespace Planetarium.Core.Domain;

/// <summary>
/// One row of the <c>v_backup_overview</c> view: a backup with its system, world, job and how many of
/// its copies are in each state. Read-only; the view is created by a migration.
/// </summary>
public class BackupOverview
{
    public int BackupId { get; set; }

    public DateTime CreatedUtc { get; set; }

    /// <summary>Null when the system was deleted; <see cref="InstanceName"/> then holds the name the backup was made under.</summary>
    public int? InstanceId { get; set; }

    public required string InstanceName { get; set; }

    public int? WorldId { get; set; }

    public string? WorldTitle { get; set; }

    public required string FoundryVersion { get; set; }

    public string? Notes { get; set; }

    public required string FileName { get; set; }

    public long SizeBytes { get; set; }

    /// <summary>Null when the job is gone (it is removed with its system).</summary>
    public JobStatus? JobStatus { get; set; }

    public JobTrigger? TriggeredBy { get; set; }

    public long Copies { get; set; }

    public long VerifiedCopies { get; set; }

    public long CopiedCopies { get; set; }

    public long PendingCopies { get; set; }

    public long FailedCopies { get; set; }
}
