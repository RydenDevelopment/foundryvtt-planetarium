namespace Planetarium.Core.Repositories;

/// <summary>Read-only reports that group and count rows (GROUP BY with aggregates).</summary>
public interface IReportRepository
{
    /// <summary>Backups per system, from the <c>v_backup_overview</c> view, the largest total first.</summary>
    Task<IReadOnlyList<BackupsPerSystem>> BackupsPerSystemAsync(CancellationToken ct = default);

    /// <summary>Events per system by severity, the most errors first.</summary>
    Task<IReadOnlyList<EventsPerSystem>> EventsPerSystemAsync(CancellationToken ct = default);
}

/// <param name="InstanceId">Null when the system was deleted; the name is then the one its backups were made under.</param>
public sealed record BackupsPerSystem(
    int? InstanceId,
    string SystemName,
    int Backups,
    int ManualBackups,
    long TotalBytes,
    long AverageBytes,
    DateTime LastBackupUtc,
    int PendingCopies,
    int FailedCopies);

/// <param name="InstanceId">Null for events about Planetarium itself, or about a system that was deleted.</param>
/// <param name="SystemName">Null for events about Planetarium itself.</param>
public sealed record EventsPerSystem(
    int? InstanceId,
    string? SystemName,
    int Events,
    int Info,
    int Warnings,
    int Errors,
    DateTime LastEventUtc,
    int FailedAlerts);
