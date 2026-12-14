using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

/// <summary>
/// Reads the Backups page: backup history (from the <c>v_backup_overview</c> view), schedules and
/// destinations. Read-only for now; making, restoring and deleting backups come with the backup feature.
/// </summary>
public interface IBackupRepository
{
    /// <summary>One page of backups, newest first.</summary>
    /// <param name="systemName">Only the backups of the system with this name (as shown in the history); null for all.</param>
    Task<PagedResult<BackupOverview>> GetHistoryAsync(string? systemName, int page, int pageSize, CancellationToken ct = default);

    /// <summary>The system names in the backup history, for the filter, by name. At most <see cref="Paging.MaxPageSize"/>.</summary>
    Task<IReadOnlyList<string>> GetHistorySystemsAsync(CancellationToken ct = default);

    /// <summary>One page of schedules by system name, each with the destinations it copies to.</summary>
    Task<PagedResult<ScheduleSummary>> GetSchedulesAsync(int page, int pageSize, CancellationToken ct = default);

    /// <summary>One page of destinations by name, each with what it stores.</summary>
    Task<PagedResult<DestinationSummary>> GetDestinationsAsync(int page, int pageSize, CancellationToken ct = default);
}

/// <param name="SystemArchived">True if the system is archived (its schedule is kept).</param>
/// <param name="WorldTitle">Null when the schedule backs up the whole system.</param>
/// <param name="Destinations">The names of the destinations it copies to, by name.</param>
public sealed record ScheduleSummary(
    int Id,
    int InstanceId,
    string SystemName,
    bool SystemArchived,
    string? WorldTitle,
    string Cron,
    int KeepDaily,
    int KeepWeekly,
    int KeepMonthly,
    bool IsEnabled,
    DateTime? LastRunUtc,
    IReadOnlyList<string> Destinations);

/// <param name="CredentialsSecret">The name of the secret with its login, if it needs one.</param>
/// <param name="Copies">Backup copies on this destination, in any state.</param>
/// <param name="FailedCopies">Copies that failed.</param>
/// <param name="StoredBytes">The size of the backups copied there (Copied or Verified).</param>
/// <param name="Schedules">The schedules that copy to it.</param>
public sealed record DestinationSummary(
    int Id,
    string Name,
    DestinationKind Kind,
    string Location,
    string? CredentialsSecret,
    bool IsEnabled,
    int Copies,
    int FailedCopies,
    long StoredBytes,
    int Schedules);
