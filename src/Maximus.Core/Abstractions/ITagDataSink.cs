//using Maximus.Core.Domain;

//namespace Maximus.Core.Abstractions;

///// <summary>A destination for tag readings (CSV, SQL history, ...). Fan-out target.</summary>
//public interface ITagDataSink
//{
//    string Name { get; }
//    Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct);
//}
using Maximus.Core.Domain;

namespace Maximus.Core.Abstractions;

/// <summary>A destination for tag readings (CSV, SQL history, ...). Fan-out target.</summary>
public interface ITagDataSink
{
    string Name { get; }
    Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct);
}

/// <summary>
/// Marks a sink that must NOT receive store-and-forward replays.
///
/// <para>Added 2026-07-23. <c>StoreForwardHostedService</c> re-drives a persisted batch through
/// <c>BatchDispatcher.DispatchAsync</c>, which fans out to EVERY registered sink. That is correct
/// for <c>SqlTagHistorySink</c> � the point of store-and-forward is to land those historian rows
/// late � but it is actively harmful for <c>DynamicMappingSink</c>, which is a state machine over
/// live process data, not a row-per-reading writer:</para>
///
/// <list type="bullet">
///   <item><description>Replayed readings are pushed into the per-tag accumulators, so a batch
///   record closed minutes later can carry min/max/avg values belonging to an EARLIER batch.
///   In a GMP record that is a falsified result, not a delayed one.</description></item>
///   <item><description>The replayed batch still contains the trigger tag, so the sink re-evaluates
///   the edge against stale data � either re-firing a batch row that was already written, or
///   clobbering the remembered trigger level so the next REAL edge is missed.</description></item>
/// </list>
///
/// <para>A sink implementing this interface is skipped when the dispatcher is invoked with
/// <c>isReplay: true</c>. Its data is not lost: the mapped write either succeeded originally, or
/// failed and was alerted through <c>IWriteFailureNotifier</c>, which is the path an operator is
/// expected to act on.</para>
/// </summary>
public interface IReplayExcludedSink
{
}
