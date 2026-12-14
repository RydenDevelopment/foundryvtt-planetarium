namespace Planetarium.Core.Domain;

/// <summary>Something that happened at one moment; the admin log. Sent as notifications.</summary>
public class Event
{
    public int Id { get; set; }

    public DateTime OccurredUtc { get; set; }

    public EventSeverity Severity { get; set; }

    /// <summary>e.g. "ContainerCrashed", "WorldArchived", "JobFailed". Free text, written by the app.</summary>
    public required string Type { get; set; }

    public required string Message { get; set; }

    /// <summary>Null when the event isn't about an instance, or the instance was deleted.</summary>
    public int? InstanceId { get; set; }

    /// <summary>The instance's name when the event happened (kept after the instance is deleted).</summary>
    public string? InstanceName { get; set; }

    public int? JobId { get; set; }
}

public enum EventSeverity { Info, Warning, Error }
