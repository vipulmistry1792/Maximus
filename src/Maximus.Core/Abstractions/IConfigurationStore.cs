using Maximus.Core.Domain.Entities;

namespace Maximus.Core.Abstractions;

/// <summary>
/// Reads the database-backed configuration that the Maximus.ConfigUI MVC app maintains.
/// The service consults this instead of (or layered over) appsettings.json, so changing
/// a protocol, tag, alarm limit, table mapping or logging option is a UI action rather
/// than a file edit + redeploy.
/// </summary>
public interface IConfigurationStore
{
    Task<IReadOnlyList<ServerConfiguration>> GetServersAsync(CancellationToken ct);
    Task<IReadOnlyList<TagMaster>> GetTagsAsync(CancellationToken ct);
    Task<IReadOnlyList<TagConfiguration>> GetTagConfigsAsync(CancellationToken ct);
    Task<IReadOnlyList<AlarmConfiguration>> GetAlarmConfigsAsync(CancellationToken ct);
    Task<IReadOnlyList<TagWriteMapping>> GetWriteMappingsAsync(CancellationToken ct);
    Task<IReadOnlyList<MappingPostAction>> GetPostActionsAsync(CancellationToken ct);

    /// <summary>
    /// What to do when a mapped batch-record write FAILS: which WinCC tag to drive so the
    /// operator station raises an alarm, and whether to log a database alert. The mirror of
    /// <see cref="GetPostActionsAsync"/>, which only runs on success.
    /// </summary>
    Task<IReadOnlyList<WriteFailureAction>> GetWriteFailureActionsAsync(CancellationToken ct);

    Task<LoggingConfiguration?> GetActiveLoggingConfigAsync(CancellationToken ct);

    /// <summary>Bumped whenever the ConfigUI saves; the service polls this to hot-reload.</summary>
    Task<DateTimeOffset> GetLastChangedUtcAsync(CancellationToken ct);
}
