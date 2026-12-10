namespace Planetarium.Core.Domain;

/// <summary>When backups of an instance (or one of its worlds) run, and how many are kept.</summary>
public class BackupSchedule
{
    public int Id { get; set; }

    public int InstanceId { get; set; }

    /// <summary>Null = the whole instance. Otherwise always one of the instance's own worlds (composite key).</summary>
    public int? WorldId { get; set; }

    /// <summary>Cron expression, e.g. "0 4 * * *".</summary>
    public required string Cron { get; set; }

    public short KeepDaily { get; set; }

    public short KeepWeekly { get; set; }

    public short KeepMonthly { get; set; }

    public bool IsEnabled { get; set; } = true;

    /// <summary>Used at startup to find runs missed while Planetarium was down.</summary>
    public DateTime? LastRunUtc { get; set; }

    public List<BackupScheduleDestination> Destinations { get; set; } = [];
}

/// <summary>A destination a schedule copies its backups to (junction between schedules and destinations).</summary>
public class BackupScheduleDestination
{
    public int ScheduleId { get; set; }

    public int DestinationId { get; set; }
}
