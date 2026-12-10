using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc.Da;

/// <summary>
/// Concrete <see cref="IOpcDaClient"/> for classic (COM) OPC DA servers, implemented with
/// late-bound COM over the OPC Foundation "OPC Automation" wrapper (ProgID OPC.Automation)
/// that ships with the OPC Core Components Redistributable. Late binding via reflection
/// means the project compiles with no interop assembly or vendor SDK, and binds at runtime
/// to whatever DA server is installed on the host.
///
/// COM/OPC DA is single-threaded-apartment; all COM calls are marshalled onto one dedicated
/// STA thread. DA classic has no managed event story through late binding, so this client
/// polls each active group's items from the device at the group UpdateRate and raises
/// <see cref="DataChanged"/> on value/quality change — functionally equivalent for
/// historisation. For true async DataChange callbacks, replace this with a typed-interop
/// implementation of IOpcDaClient (the interface boundary keeps the rest of the system intact).
///
/// ============================================================================
///  STATUS: NOT CURRENTLY IN USE
/// ============================================================================
/// <para><b>This class is not instantiated anywhere.</b> <c>DependencyInjection.cs</c> registers
/// <see cref="OpcDaComClient"/> — the native-COM implementation — as the DA client factory. This
/// file is retained as the fallback for hosts where the OPC Core Components Redistributable is
/// present but native <c>IOPCServer</c> interop is not viable. It must still COMPILE, which is why
/// the fix below matters even though the class is dormant.</para>
///
/// ============================================================================
///  REVISION 2026-07-23
/// ============================================================================
/// <para><b>1. Build break repaired.</b> The timer callback had been edited to read
/// <c>_pump.Run(() =&gt; PollGroup(group))</c>. Neither identifier exists in this class: the poll
/// method here is <see cref="PollItems"/> and the local group variable is <c>grp</c>. Those names
/// belong to <see cref="OpcDaComClient"/>, which is a different implementation with a
/// <c>GroupHandle</c> type and a <c>_groups</c> list. The result was two CS0103 errors and a failed
/// build. Restored to <c>PollItems(itemIds)</c>.</para>
///
/// <para><b>2. Poll re-entrancy guard added.</b> This class had the same defect as its sibling: the
/// timer queued a fresh poll on every tick regardless of whether the previous one had returned.
/// Since every COM call is serialised onto one STA thread, a blocking read (a failing DCOM link
/// has an RPC timeout measured in tens of seconds) meant each tick piled another job onto
/// <c>StaPump._q</c>, an unbounded <see cref="BlockingCollection{T}"/>. While that backlog drains,
/// the same STA thread cannot service <see cref="WriteAsync"/> — so the mapping sink's post-action
/// handshake, which resets the batch trigger tag to 0, is blocked behind it. A stalled handshake is
/// how a PLC ends up re-firing a trigger the service has already consumed.</para>
///
/// <para><b>3. Failure logging throttled</b> for the same reason as the sibling class: a dead
/// server produced thousands of identical warnings per day and buried the batch-record lines.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class OpcDaAutomationClient : IOpcDaClient
{
    private readonly ILogger _log;
    private readonly StaPump _pump = new();
    private object? _server;                                   // OPCServer COM object
    private readonly ConcurrentDictionary<string, object> _items = new();   // itemId -> OPCItem
    private readonly ConcurrentDictionary<string, (object? v, short q)> _last = new();
    private readonly List<Timer> _timers = new();
    private object? _adhocGroup;
    private int _handleSeq;

    /// <summary>
    /// Poll re-entrancy guard, keyed by group name (0 = idle, 1 = a poll is queued or running).
    /// A skipped tick is harmless — the next poll reads the current value anyway.
    /// </summary>
    private readonly ConcurrentDictionary<string, int> _pollBusy = new();

    /// <summary>Throttles the read-failure warning so a dead server cannot flood the log.</summary>
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, int Count)> _readFailures = new();

    public event EventHandler<OpcDaItemUpdate>? DataChanged;
    public event EventHandler<bool>? ConnectionStateChanged;
    public OpcDaAutomationClient(ILogger log) => _log = log;

    public Task ConnectAsync(string progId, CancellationToken ct) => _pump.Run(() =>
    {
        var t = Type.GetTypeFromProgID("OPC.Automation.1", throwOnError: false)
             ?? Type.GetTypeFromProgID("OPC.Automation", throwOnError: false)
             ?? throw new InvalidOperationException(
                 "OPC Automation wrapper not found. Install the OPC Core Components Redistributable on this host.");
        _server = Activator.CreateInstance(t)
                  ?? throw new InvalidOperationException("Could not create OPCServer COM object.");
        Inv(_server, "Connect", progId);
        _log.LogInformation("OPC DA connected to {ProgId}", progId);
    });

    public Task AddGroupAsync(string groupName, int updateRateMs, float deadband, string[] itemIds, CancellationToken ct) => _pump.Run(() =>
    {
        var groups = Get(_server!, "OPCGroups");
        var grp = Inv(groups!, "Add", groupName)!;
        Set(grp, "UpdateRate", updateRateMs);
        if (deadband > 0) Set(grp, "DeadBand", deadband);
        Set(grp, "IsActive", true);
        Set(grp, "IsSubscribed", false);

        var items = Get(grp, "OPCItems")!;
        var added = 0;
        foreach (var id in itemIds)
        {
            try
            {
                var item = Inv(items, "AddItem", id, ++_handleSeq)!;
                _items[id] = item;
                added++;
            }
            catch (Exception ex) { _log.LogWarning(ex, "OPC DA AddItem failed for {Item}", id); }
        }

        // Poll this group's items from the device at the update rate; raise DataChanged on change.
        // The guard makes a tick SKIP while the previous poll is still outstanding, instead of
        // stacking another job on the single STA thread.
        _pollBusy[groupName] = 0;

        var timer = new Timer(_ =>
        {
            if (!_pollBusy.TryUpdate(groupName, 1, 0)) return;   // previous poll still running

            _ = _pump.Run(() => PollItems(groupName, itemIds))
                     .ContinueWith(_ => _pollBusy[groupName] = 0,
                                   TaskContinuationOptions.ExecuteSynchronously);
        }, null, 200, Math.Max(100, updateRateMs));

        _timers.Add(timer);

        _log.LogInformation("OPC DA group '{Group}' created: {Added}/{Total} items, {Rate} ms.",
            groupName, added, itemIds.Length, updateRateMs);
    });

    public Task WriteAsync(string itemId, object? value, CancellationToken ct) => _pump.Run(() =>
    {
        EnsureAdhoc(new[] { itemId });

        if (!_items.TryGetValue(itemId, out var item))
            throw new InvalidOperationException($"OPC item '{itemId}' not found.");

        Inv(item, "Write", value);

        _log.LogInformation("OPC DA wrote {Value} to {Item}", value, itemId);
    });

    /// <summary>
    /// Reads every item in the group from the DEVICE and publishes only what changed.
    ///
    /// <para><b>Report-by-exception matters to the batch logic.</b> A trigger tag therefore produces
    /// exactly two readings per cycle — the 0→1 pulse and the 1→0 handshake reset — and nothing in
    /// between. The mapping sink's edge detector must replay the reading stream in order to survive
    /// that; see <c>DynamicMappingSink.EvaluateTrigger</c>.</para>
    /// </summary>
    private void PollItems(string groupName, string[] itemIds)
    {
        foreach (var id in itemIds)
        {
            if (!_items.TryGetValue(id, out var item)) continue;
            try
            {
                var (val, qual, ts) = ReadItem(item);
                if (_last.TryGetValue(id, out var prev) && Equals(prev.v, val) && prev.q == qual)
                    continue;                              // unchanged — nothing to publish

                _last[id] = (val, qual);
                DataChanged?.Invoke(this, new OpcDaItemUpdate(id, val, qual, ts));
            }
            catch (Exception ex)
            {
                LogReadFailure(groupName, id, ex);
            }
        }
    }

    /// <summary>
    /// Reports the first read failure per group with its stack, then one summary per minute.
    /// A dead DCOM link fails on every item of every tick; logging each one buries the handful of
    /// lines that describe actual batch records.
    /// </summary>
    private void LogReadFailure(string groupName, string itemId, Exception ex)
    {
        var now = DateTimeOffset.UtcNow;
        var (at, count) = _readFailures.GetValueOrDefault(groupName, (DateTimeOffset.MinValue, 0));

        if (now - at > TimeSpan.FromMinutes(1))
        {
            if (count > 0)
                _log.LogWarning(ex, "OPC DA read failed for {Item} in group '{Group}', and {Count} " +
                                    "further time(s) in the last minute.", itemId, groupName, count);
            else
                _log.LogWarning(ex, "OPC DA read failed for {Item} in group '{Group}'.", itemId, groupName);

            _readFailures[groupName] = (now, 0);
        }
        else
        {
            _readFailures[groupName] = (at, count + 1);
        }
    }

    public Task<IReadOnlyList<OpcDaItemUpdate>> ReadAsync(string[] itemIds, CancellationToken ct) => _pump.Run(() =>
    {
        EnsureAdhoc(itemIds);
        var list = new List<OpcDaItemUpdate>(itemIds.Length);
        foreach (var id in itemIds)
        {
            if (!_items.TryGetValue(id, out var item)) continue;
            var (val, qual, ts) = ReadItem(item);
            list.Add(new OpcDaItemUpdate(id, val, qual, ts));
        }
        return (IReadOnlyList<OpcDaItemUpdate>)list;
    });

    private void EnsureAdhoc(string[] itemIds)
    {
        var missing = itemIds.Where(i => !_items.ContainsKey(i)).ToArray();
        if (missing.Length == 0) return;
        if (_adhocGroup is null)
        {
            var groups = Get(_server!, "OPCGroups");
            _adhocGroup = Inv(groups!, "Add", "CCS_Adhoc")!;
            Set(_adhocGroup, "IsActive", true);
            Set(_adhocGroup, "IsSubscribed", false);
        }
        var items = Get(_adhocGroup, "OPCItems")!;
        foreach (var id in missing)
        {
            try { _items[id] = Inv(items, "AddItem", id, ++_handleSeq)!; }
            catch (Exception ex) { _log.LogWarning(ex, "OPC DA adhoc AddItem failed for {Item}", id); }
        }
    }

    // OPCItem.Read(Source, [out]Value, [out]Quality, [out]TimeStamp); Source 1=cache, 2=device.
    private static (object? val, short qual, DateTimeOffset ts) ReadItem(object item)
    {
        object?[] args = { 2, null, null, null };
        var pm = new ParameterModifier(4); pm[1] = pm[2] = pm[3] = true;
        item.GetType().InvokeMember("Read", BindingFlags.InvokeMethod, null, item, args, new[] { pm }, null, null);
        var val = args[1];
        short qual = args[2] is null ? (short)0 : Convert.ToInt16(args[2]);
        var ts = args[3] is DateTime dt
            ? new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc))
            : DateTimeOffset.UtcNow;
        return (val, qual, ts);
    }

    public Task<bool> IsConnectedAsync(CancellationToken ct) => _pump.Run(() =>
    {
        if (_server is null) return false;
        try { var state = Get(_server, "ServerState"); return state is not null && Convert.ToInt32(state) == 1; /*OPCRunning*/ }
        catch { return false; }
    });

    public Task DisconnectAsync(CancellationToken ct) => _pump.Run(() =>
    {
        foreach (var t in _timers) t.Dispose();
        _timers.Clear();
        _pollBusy.Clear();
        _readFailures.Clear();
        try { if (_server is not null) Inv(_server, "Disconnect"); } catch { /* best effort */ }
        _server = null; _items.Clear(); _adhocGroup = null; _last.Clear();
    }).ContinueWith(_ => { _pump.Dispose(); }, CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    // ---- reflection helpers for late-bound COM ----
    private static object? Inv(object target, string name, params object?[] args)
        => target.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, target, args);
    private static object? Get(object target, string name)
        => target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, null);
    private static void Set(object target, string name, object? value)
        => target.GetType().InvokeMember(name, BindingFlags.SetProperty, null, target, new[] { value });

    /// <summary>Dedicated STA thread that serialises all COM interaction.</summary>
    private sealed class StaPump : IDisposable
    {
        private readonly BlockingCollection<Action> _q = new();
        private readonly Thread _thread;

        public StaPump()
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "OpcDaSta" };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        // Each job already routes its own exceptions to its TaskCompletionSource, so nothing
        // should escape here. The catch exists only so one rogue job cannot kill the pump thread
        // and silently freeze every subsequent COM call.
        private void Loop()
        {
            foreach (var job in _q.GetConsumingEnumerable())
            {
                try { job(); } catch { /* already surfaced through the job's TCS */ }
            }
        }

        public Task Run(Action action)
        {
            var tcs = new TaskCompletionSource();
            _q.Add(() => { try { action(); tcs.SetResult(); } catch (Exception ex) { tcs.SetException(ex); } });
            return tcs.Task;
        }

        public Task<T> Run<T>(Func<T> func)
        {
            var tcs = new TaskCompletionSource<T>();
            _q.Add(() => { try { tcs.SetResult(func()); } catch (Exception ex) { tcs.SetException(ex); } });
            return tcs.Task;
        }

        public void Dispose() => _q.CompleteAdding();
    }
}