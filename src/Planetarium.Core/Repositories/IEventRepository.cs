using Planetarium.Core.Domain;

namespace Planetarium.Core.Repositories;

/// <summary>Reads the event log.</summary>
public interface IEventRepository
{
    /// <summary>One page of events, newest first, with the name of the system each is about.</summary>
    Task<PagedResult<EventEntry>> GetLatestAsync(int page, int pageSize, CancellationToken ct = default);
}

/// <param name="InstanceId">Null for events about Planetarium itself, or about a system that was deleted.</param>
/// <param name="SystemName">The system's current name, else the name saved with the event; null for Planetarium itself.</param>
public sealed record EventEntry(
    int Id,
    DateTime OccurredUtc,
    EventSeverity Severity,
    string Type,
    string Message,
    int? InstanceId,
    string? SystemName);
