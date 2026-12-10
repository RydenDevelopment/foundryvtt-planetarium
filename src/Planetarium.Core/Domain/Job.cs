namespace Planetarium.Core.Domain;

/// <summary>An operation Planetarium runs, with a start, an end and a result.</summary>
public class Job
{
    public int Id { get; set; }

    /// <summary>The instance it runs on. Null for Planetarium-wide jobs.</summary>
    public int? InstanceId { get; set; }

    public JobType Type { get; set; }

    public JobTrigger TriggeredBy { get; set; }

    public JobStatus Status { get; set; } = JobStatus.Queued;

    public DateTime QueuedUtc { get; set; }

    public DateTime? StartedUtc { get; set; }

    public DateTime? FinishedUtc { get; set; }

    public string? ErrorMessage { get; set; }
}

public enum JobType { Backup, Restore, Clone, Start, Stop, Scan }

public enum JobTrigger { Schedule, User, System }

public enum JobStatus { Queued, Running, Succeeded, Failed, Cancelled }
