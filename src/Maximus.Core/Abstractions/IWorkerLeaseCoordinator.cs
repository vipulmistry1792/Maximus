namespace Maximus.Core.Abstractions;

/// <summary>
/// Coordinates active/standby leader election across redundant Maximus.Worker nodes.
/// When leader election is disabled, the node operates in Standalone active mode.
/// </summary>
public interface IWorkerLeaseCoordinator
{
    bool IsLeader { get; }
    string CurrentLeaderNodeId { get; }
    string HaRole { get; }
    Task<bool> TryAcquireOrRenewAsync(CancellationToken ct = default);
    Task ReleaseAsync(CancellationToken ct = default);
}
