namespace Planetarium.Core.Domain;

/// <summary>Where notifications go: a Discord webhook, an ntfy topic or an email address.</summary>
public class NotificationTarget
{
    public int Id { get; set; }

    /// <summary>Unique name.</summary>
    public required string Name { get; set; }

    public NotificationKind Kind { get; set; }

    /// <summary>Name of the secret with the webhook URL, topic or address.</summary>
    public required string TargetSecret { get; set; }

    /// <summary>Only events at or above this severity are sent.</summary>
    public EventSeverity MinSeverity { get; set; } = EventSeverity.Warning;

    public bool IsEnabled { get; set; } = true;
}

/// <summary>One event sent to one target (junction between events and notification targets).</summary>
public class EventDelivery
{
    public int EventId { get; set; }

    public int TargetId { get; set; }

    public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;

    public short Attempts { get; set; }

    public DateTime? SentUtc { get; set; }

    public string? ErrorMessage { get; set; }
}

public enum NotificationKind { Discord, Ntfy, Email }

public enum DeliveryStatus { Pending, Sent, Failed }
