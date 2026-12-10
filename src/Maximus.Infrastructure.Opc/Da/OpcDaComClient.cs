using Maximus.Infrastructure.Opc.Da;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;

namespace Maximus.Infrastructure.Opc.Da;

/// <summary>
/// OPC DA client that talks to the server's NATIVE COM interfaces (IOPCServer, IOPCItemMgt,
/// IOPCSyncIO) directly.
///
/// WHY THIS EXISTS: the previous client used the "OPC Automation" wrapper (ProgID
/// OPC.Automation, OPCDAAuto.dll). That wrapper is an OPTIONAL redistributable and is not
/// installed on most WinCC machines, giving:
///
///     COMException 0x80040154 REGDB_E_CLASSNOTREG
///     Retrieving the COM class factory for component with CLSID {28E68F9A-...} failed
///
/// even though the DA server itself (OPCServer.WinCC.1) is perfectly healthy. Every real OPC
/// client (OPC Expert, Matrikon, WinCC itself) uses the custom interfaces below, so this
/// client works against a stock WinCC install with NOTHING extra to register.
///
/// Bitness note: the server is an out-of-proc EXE reached via COM/DCOM, so x64 and x86 both
/// work. (The old wrapper was an in-proc DLL, so it also imposed a bitness match — another
/// reason to be rid of it.)
///
/// COM is single-threaded-apartment; every call is marshalled onto one dedicated STA thread.
/// DA change notification requires an IConnectionPoint callback, so instead this client polls
/// each group at its update rate via IOPCSyncIO.Read(DEVICE) and raises DataChanged when a
/// value or quality actually changes — functionally equivalent for historisation.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class OpcDaComClient : IOpcDaClient
{
    private readonly ILogger _log;
    private readonly StaPump _pump = new();

    private object? _server;                       // the DA server COM object
    private readonly List<GroupHandle> _groups = new();
    private readonly List<Timer> _timers = new();

    /// <summary>
    /// Poll re-entrancy guard, one entry per group (0 = idle, 1 = a poll is queued or running).
    ///
    /// <para>Added 2026-07-23. The timer callback used to queue a PollGroup on EVERY tick with no
    /// regard for whether the previous one had finished. All COM work is marshalled onto a single
    /// STA thread, so when IOPCSyncIO.Read blocks — which is exactly what happens once DCOM starts
    /// failing, with an RPC timeout measured in tens of seconds — each tick piled another job onto
    /// StaPump._q, an unbounded BlockingCollection. The 3,022 (22-07) and 2,279 (23-07)
    /// "OPC DA group poll failed" warnings are ONE backlog draining, not that many real polls, and
    /// while the backlog drains the same STA thread cannot service WriteAsync — so the mapping
    /// sink's post-action handshake (resetting the batch trigger to 0) is blocked too.</para>
    ///
    /// <para>Skipping a tick is harmless: the next poll reads the current value anyway.</para>
    /// </summary>
    private readonly ConcurrentDictionary<int, int> _pollBusy = new();

    /// <summary>Throttles the poll-failure warning so a dead server cannot flood the log.</summary>
    private readonly ConcurrentDictionary<int, (DateTimeOffset At, int Count)> _pollFailures = new();
    private readonly ConcurrentDictionary<string, (object? v, short q)> _last = new();
    private GroupHandle? _adhoc;
    private int _handleSeq;
    private int _connectionState;

    public event EventHandler<OpcDaItemUpdate>? DataChanged;
    public event EventHandler<OpcDaItemUpdate>? DataReceived;
    public event EventHandler<bool>? ConnectionStateChanged;
    public OpcDaComClient(ILogger log) => _log = log;
    private void SetConnectionState(bool connected)
    {
        var newState = connected ? 1 : 0;

        if (Interlocked.Exchange(
                ref _connectionState,
                newState) == newState)
        {
            return;
        }

        ConnectionStateChanged?.Invoke(
            this,
            connected);
    }
    private sealed class GroupHandle
    {
        public int ServerHandle;
        public IOPCItemMgt ItemMgt = null!;
        public IOPCSyncIO SyncIO = null!;
        public readonly Dictionary<string, int> ItemServerHandles = new(StringComparer.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------- connect
    public Task ConnectAsync(
        string progId,
        CancellationToken ct)
        => _pump.Run(() =>
        {
            try
            {
                var type = Type.GetTypeFromProgID(
                progId,
                throwOnError: false)
                ?? throw new InvalidOperationException(
                    $"OPC DA server '{progId}' is not registered on this machine. " +
                    "Check the ProgID (e.g. OPCServer.WinCC.1) and that WinCC is installed.");

                _server = Activator.CreateInstance(type)
                ?? throw new InvalidOperationException(
                    $"Could not create the OPC DA server '{progId}'.");

                if (_server is not IOPCServer)
                    throw new InvalidOperationException(
                    $"'{progId}' does not implement IOPCServer — " +
                    "it is not an OPC DA server.");

                SetConnectionState(true);

                _log.LogInformation(
                "OPC DA connected to {ProgId} via native COM.",
                progId);
            }
            catch
            {
                SetConnectionState(false);
                throw;
            }
        });
    //public Task ConnectAsync(string progId, CancellationToken ct) => _pump.Run(() =>
    //{
    //    var type = Type.GetTypeFromProgID(progId, throwOnError: false)
    //        ?? throw new InvalidOperationException(
    //            $"OPC DA server '{progId}' is not registered on this machine. " +
    //            "Check the ProgID (e.g. OPCServer.WinCC.1) and that WinCC is installed.");

    //    _server = Activator.CreateInstance(type)
    //        ?? throw new InvalidOperationException($"Could not create the OPC DA server '{progId}'.");

    //    if (_server is not IOPCServer)
    //        throw new InvalidOperationException(
    //            $"'{progId}' does not implement IOPCServer — it is not an OPC DA server.");

    //    _log.LogInformation("OPC DA connected to {ProgId} via native COM (no Automation wrapper needed).", progId);
    //});

    // ---------------------------------------------------------------- groups + items

    public Task AddGroupAsync(string groupName, int updateRateMs, float deadband, string[] itemIds, CancellationToken ct)
        => _pump.Run(() =>
        {
            var group = CreateGroup(groupName, updateRateMs, deadband);
            AddItems(group, itemIds);
            _groups.Add(group);

            // Poll this group from the DEVICE at its update rate; raise DataChanged on change.
            // The guard makes a tick SKIP while the previous poll is still outstanding, instead of
            // stacking another job on the single STA thread.
            var groupKey = group.ServerHandle;
            _pollBusy[groupKey] = 0;

            var timer = new Timer(_ =>
            {
                if (!_pollBusy.TryUpdate(groupKey, 1, 0)) return;   // previous poll still running

                _ = _pump.Run(() => PollGroup(group))
                         .ContinueWith(_ => _pollBusy[groupKey] = 0,
                                       TaskContinuationOptions.ExecuteSynchronously);
            }, null, 200, Math.Max(100, updateRateMs));
            _timers.Add(timer);

            _log.LogInformation("OPC DA group '{Group}' created: {Added}/{Total} items, {Rate} ms.",
                groupName, group.ItemServerHandles.Count, itemIds.Length, updateRateMs);
        });

    private GroupHandle CreateGroup(string name, int updateRateMs, float deadband)
    {
        if (_server is not IOPCServer srv)
            throw new InvalidOperationException("OPC DA server is not connected; cannot create group.");

        IntPtr pDeadband = IntPtr.Zero;
        try
        {
            if (deadband > 0)
            {
                pDeadband = Marshal.AllocCoTaskMem(sizeof(float));
                Marshal.StructureToPtr(deadband, pDeadband, false);
            }

            var iid = typeof(IOPCItemMgt).GUID;
            srv.AddGroup(name, true, updateRateMs, ++_handleSeq, IntPtr.Zero, pDeadband,
                LOCALE_ID, out var hServer, out _, ref iid, out var pUnk);

            var itemMgt = (IOPCItemMgt)pUnk;
            return new GroupHandle
            {
                ServerHandle = hServer,
                ItemMgt = itemMgt,
                SyncIO = (IOPCSyncIO)itemMgt      // same COM object, different interface
            };
        }
        finally
        {
            if (pDeadband != IntPtr.Zero) Marshal.FreeCoTaskMem(pDeadband);
        }
    }

    private void AddItems(GroupHandle group, string[] itemIds)
    {
        if (itemIds.Length == 0) return;

        var defs = new OPCITEMDEF[itemIds.Length];
        for (int i = 0; i < itemIds.Length; i++)
        {
            defs[i] = new OPCITEMDEF
            {
                szAccessPath = string.Empty,
                szItemID = itemIds[i],
                bActive = true,
                hClient = i + 1,
                dwBlobSize = 0,
                pBlob = IntPtr.Zero,
                vtRequestedDataType = VT_EMPTY,     // let the server pick its canonical type
                wReserved = 0
            };
        }

        group.ItemMgt.AddItems(defs.Length, defs, out var pResults, out var pErrors);

        try
        {
            var errors = new int[defs.Length];
            Marshal.Copy(pErrors, errors, 0, defs.Length);

            var size = Marshal.SizeOf<OPCITEMRESULT>();
            for (int i = 0; i < defs.Length; i++)
            {
                if (errors[i] < 0)      // negative HRESULT = failed
                {
                    _log.LogWarning("OPC DA AddItem failed for '{Item}' (0x{Err:X8}) — check the ItemID.",
                        itemIds[i], errors[i]);
                    continue;
                }

                var res = Marshal.PtrToStructure<OPCITEMRESULT>(pResults + i * size);
                group.ItemServerHandles[itemIds[i]] = res.hServer;
                _log.LogInformation(
                                "OPC Added Item: {Item}",
                                itemIds[i]);
                if (res.pBlob != IntPtr.Zero) Marshal.FreeCoTaskMem(res.pBlob);
            }
        }
        finally
        {
            if (pResults != IntPtr.Zero) Marshal.FreeCoTaskMem(pResults);
            if (pErrors != IntPtr.Zero) Marshal.FreeCoTaskMem(pErrors);
        }
    }

    // ---------------------------------------------------------------- read

    private void PollGroup(GroupHandle group)
    {
        if (group.ItemServerHandles.Count == 0) return;
        try
        {
            var ids = group.ItemServerHandles.Keys.ToArray();
            var handles = group.ItemServerHandles.Values.ToArray();

            var states = ReadStates(group, handles);
            SetConnectionState(true);
            for (int i = 0; i < ids.Length && i < states.Length; i++)
            {
                //var (val, qual, ts) = states[i];
                //if (_last.TryGetValue(ids[i], out var prev) && Equals(prev.v, val) && prev.q == qual)
                //    continue;                              // unchanged — nothing to publish

                //_last[ids[i]] = (val, qual);
                //DataChanged?.Invoke(this, new OpcDaItemUpdate(ids[i], val, qual, ts));
                var (val, qual, ts) = states[i];

                // Always notify for live cache
                DataReceived?.Invoke(this,
                    new OpcDaItemUpdate(ids[i], val, qual, ts));

                // Only notify changes for historian/queue
                if (_last.TryGetValue(ids[i], out var prev) &&
                    Equals(prev.v, val) &&
                    prev.q == qual)
                {
                    continue;
                }

                _last[ids[i]] = (val, qual);
                DataChanged?.Invoke(this,
                    new OpcDaItemUpdate(ids[i], val, qual, ts));
            }
        }
        catch (Exception ex)
        {
            SetConnectionState(false);

            var key = group.ServerHandle;
            var now = DateTimeOffset.UtcNow;

            var (at, count) =
                _pollFailures.GetValueOrDefault(
                    key,
                    (DateTimeOffset.MinValue, 0));

            if (now - at > TimeSpan.FromMinutes(1))
            {
                if (count > 0)
                {
                    _log.LogWarning(
                        ex,
                        "OPC DA group poll failed; " +
                        "{Count} further failure(s) occurred " +
                        "during the last minute.",
                        count);
                }
                else
                {
                    _log.LogWarning(
                        ex,
                        "OPC DA group poll failed. " +
                        "OPC DA connection marked Faulted.");
                }

                _pollFailures[key] = (now, 0);
            }
            else
            {
                _pollFailures[key] = (at, count + 1);
            }
        }
        //catch (Exception ex)
        //{
        //    // A dead DCOM link fails on every tick. Logging each one produced 5.5 MB across
        //    // 22/23-07 and buried the 25 lines that actually describe batch records. Report the
        //    // first failure with its stack, then one summary per minute.
        //    var key = group.ServerHandle;
        //    var now = DateTimeOffset.UtcNow;
        //    var (at, count) = _pollFailures.GetValueOrDefault(key, (DateTimeOffset.MinValue, 0));

        //    if (now - at > TimeSpan.FromMinutes(1))
        //    {
        //        if (count > 0)
        //            _log.LogWarning(ex, "OPC DA group poll failed, and {Count} further time(s) in " +
        //                                "the last minute.", count);
        //        else
        //            _log.LogWarning(ex, "OPC DA group poll failed.");

        //        _pollFailures[key] = (now, 0);
        //    }
        //    else
        //    {
        //        _pollFailures[key] = (at, count + 1);
        //    }
        //}
    }

    private (object? val, short qual, DateTimeOffset ts)[] ReadStates(GroupHandle group, int[] serverHandles)
    {
        group.SyncIO.Read(OPC_DS_DEVICE, serverHandles.Length, serverHandles, out var pStates, out var pErrors);

        try
        {
            var result = new (object?, short, DateTimeOffset)[serverHandles.Length];
            var size = Marshal.SizeOf<OPCITEMSTATE>();

            for (int i = 0; i < serverHandles.Length; i++)
            {
                var st = Marshal.PtrToStructure<OPCITEMSTATE>(pStates + i * size);
                result[i] = (st.vDataValue, st.wQuality, FromFileTime(st.ftTimeStamp));
            }
            return result;
        }
        finally
        {
            if (pStates != IntPtr.Zero) Marshal.FreeCoTaskMem(pStates);
            if (pErrors != IntPtr.Zero) Marshal.FreeCoTaskMem(pErrors);
        }
    }

    //public Task<IReadOnlyList<OpcDaItemUpdate>> ReadAsync(string[] itemIds, CancellationToken ct)
    //    => _pump.Run(() =>
    //    {
    //        var group = EnsureAdhoc(itemIds);
    //        var known = itemIds.Where(group.ItemServerHandles.ContainsKey).ToArray();
    //        if (known.Length == 0) return (IReadOnlyList<OpcDaItemUpdate>)Array.Empty<OpcDaItemUpdate>();

    //        var handles = known.Select(i => group.ItemServerHandles[i]).ToArray();
    //        var states = ReadStates(group, handles);
    //        SetConnectionState(true);
    //        var list = new List<OpcDaItemUpdate>(known.Length);
    //        for (int i = 0; i < known.Length && i < states.Length; i++)
    //        {
    //            var (v, q, ts) = states[i];
    //            list.Add(new OpcDaItemUpdate(known[i], v, q, ts));
    //        }
    //        return (IReadOnlyList<OpcDaItemUpdate>)list;
    //    });
    public Task<IReadOnlyList<OpcDaItemUpdate>> ReadAsync(
        string[] itemIds,
        CancellationToken ct)
        => _pump.Run(() =>
        {
            var group = EnsureAdhoc(itemIds);

            var known = itemIds
            .Where(group.ItemServerHandles.ContainsKey)
            .ToArray();

            if (known.Length == 0)
                return (IReadOnlyList<OpcDaItemUpdate>)
                Array.Empty<OpcDaItemUpdate>();

            var handles = known
            .Select(i => group.ItemServerHandles[i])
            .ToArray();

            var states = ReadStates(group, handles);

            SetConnectionState(true);

            var list = new List<OpcDaItemUpdate>(
            known.Length);

            for (int i = 0;
             i < known.Length && i < states.Length;
             i++)
            {
                var (v, q, ts) = states[i];

                list.Add(
                new OpcDaItemUpdate(
                    known[i],
                    v,
                    q,
                    ts));
            }

            return (IReadOnlyList<OpcDaItemUpdate>)list;
        });
    // ---------------------------------------------------------------- write (the handshake)

    public Task WriteAsync(string itemId, object? value, CancellationToken ct) => _pump.Run(() =>
    {
        // The tag may live in a subscribed group, or be a trigger-reset tag we've never read.
        var group = _groups.FirstOrDefault(g => g.ItemServerHandles.ContainsKey(itemId))
                    ?? EnsureAdhoc(new[] { itemId });

        if (!group.ItemServerHandles.TryGetValue(itemId, out var hServer))
            throw new InvalidOperationException($"OPC DA item '{itemId}' could not be added for write.");

        group.SyncIO.Write(1, new[] { hServer }, new[] { value! }, out var pErrors);

        try
        {
            var err = Marshal.ReadInt32(pErrors);
            if (err < 0)
                throw new InvalidOperationException(
                    $"OPC DA write to '{itemId}' failed (0x{err:X8}). " +
                    "The service account most likely has READ but not WRITE access in DCOM.");
        }

        finally
        {
            if (pErrors != IntPtr.Zero) Marshal.FreeCoTaskMem(pErrors);
        }
        SetConnectionState(true);
    });

    private GroupHandle EnsureAdhoc(string[] itemIds)
    {
        _adhoc ??= CreateGroup("MFIC_Adhoc", 1000, 0);

        var missing = itemIds.Where(i => !_adhoc.ItemServerHandles.ContainsKey(i)).ToArray();
        if (missing.Length > 0) AddItems(_adhoc, missing);
        return _adhoc;
    }

    // ---------------------------------------------------------------- status / teardown

    public Task<bool> IsConnectedAsync(CancellationToken ct) => _pump.Run(() =>
    {
        if (_server is not IOPCServer srv) return false;
        try
        {
            srv.GetStatus(out var pStatus);
            if (pStatus == IntPtr.Zero) return false;
            var state = Marshal.ReadInt32(pStatus, ServerStateOffset);
            Marshal.FreeCoTaskMem(pStatus);
            return state == OPC_STATUS_RUNNING;
        }
        catch { return false; }
    });

    //public Task DisconnectAsync(CancellationToken ct) => _pump.Run(() =>
    //{
    //    foreach (var t in _timers) t.Dispose();
    //    _timers.Clear();

    //    if (_server is IOPCServer srv)
    //    {
    //        foreach (var g in _groups.Concat(_adhoc is null ? Array.Empty<GroupHandle>() : new[] { _adhoc }))
    //        {
    //            try { srv.RemoveGroup(g.ServerHandle, false); } catch { /* best effort */ }
    //            try { Marshal.ReleaseComObject(g.ItemMgt); } catch { }
    //        }
    //    }

    //    _groups.Clear(); _adhoc = null; _last.Clear();

    //    if (_server is not null)
    //    {
    //        try { Marshal.ReleaseComObject(_server); } catch { }
    //        _server = null;
    //    }
    //}).ContinueWith(_ => _pump.Dispose(), CancellationToken.None);
    public Task DisconnectAsync(
        CancellationToken ct)
        => _pump.Run(() =>
        {
            foreach (var t in _timers)
                t.Dispose();

            _timers.Clear();

            if (_server is IOPCServer srv)
            {
                foreach (var g in _groups.Concat(
                _adhoc is null
                    ? Array.Empty<GroupHandle>()
                    : new[] { _adhoc }))
                {
                    try
                    {
                        srv.RemoveGroup(
                        g.ServerHandle,
                        false);
                    }
                    catch
                    {
                        // best effort
                    }

                    try
                    {
                        Marshal.ReleaseComObject(
                        g.ItemMgt);
                    }
                    catch
                    {
                        // best effort
                    }
                }
            }

            _groups.Clear();
            _adhoc = null;
            _last.Clear();

            if (_server is not null)
            {
                try
                {
                    Marshal.ReleaseComObject(_server);
                }
                catch
                {
                    // best effort
                }

                _server = null;
            }

            // IMPORTANT
            SetConnectionState(false);

        }).ContinueWith(
        _ => _pump.Dispose(),
        CancellationToken.None);
    // ---------------------------------------------------------------- helpers

    private const int LOCALE_ID = 0x409;           // en-US
    private const short VT_EMPTY = 0;
    private const int OPC_DS_DEVICE = 1;           // read from the device, not the cache
    private const int OPC_STATUS_RUNNING = 1;
    private const int ServerStateOffset = 44;      // OPCSERVERSTATUS.dwServerState

    private static DateTimeOffset FromFileTime(FILETIME ft)
    {
        try
        {
            long l = ((long)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;
            return l <= 0 ? DateTimeOffset.UtcNow : DateTimeOffset.FromFileTime(l);
        }
        catch { return DateTimeOffset.UtcNow; }
    }

    /// <summary>Dedicated STA thread — all COM interaction is serialised onto it.</summary>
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

        private void Loop()
        {
            foreach (var job in _q.GetConsumingEnumerable())
            {
                try { job(); } catch { /* the job itself reports faults via its TCS */ }
            }
        }

        public Task Run(Action action)
        {
            var tcs = new TaskCompletionSource();
            _q.Add(() => { try { action(); tcs.TrySetResult(); } catch (Exception ex) { tcs.TrySetException(ex); } });
            return tcs.Task;
        }

        public Task<T> Run<T>(Func<T> func)
        {
            var tcs = new TaskCompletionSource<T>();
            _q.Add(() => { try { tcs.TrySetResult(func()); } catch (Exception ex) { tcs.TrySetException(ex); } });
            return tcs.Task;
        }

        public void Dispose() { try { _q.CompleteAdding(); } catch { } }
    }
}

// ==========================================================================================
//  Native OPC DA 2.05a COM interop. These are the interfaces every real DA client uses;
//  they are implemented by the server itself, so nothing extra needs registering.
// ==========================================================================================

[ComImport, Guid("39c13a4d-011e-11d0-9675-0020afd8adb3"),
 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IOPCServer
{
    void AddGroup(
        [MarshalAs(UnmanagedType.LPWStr)] string szName,
        [MarshalAs(UnmanagedType.Bool)] bool bActive,
        int dwRequestedUpdateRate,
        int hClientGroup,
        IntPtr pTimeBias,
        IntPtr pPercentDeadband,
        int dwLCID,
        out int phServerGroup,
        out int pRevisedUpdateRate,
        ref Guid riid,
        [MarshalAs(UnmanagedType.IUnknown)] out object ppUnk);

    void GetErrorString(int dwError, int dwLocale,
        [MarshalAs(UnmanagedType.LPWStr)] out string ppString);

    void GetGroupByName([MarshalAs(UnmanagedType.LPWStr)] string szName,
        ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppUnk);

    void GetStatus(out IntPtr ppServerStatus);

    void RemoveGroup(int hServerGroup, [MarshalAs(UnmanagedType.Bool)] bool bForce);

    void CreateGroupEnumerator(int dwScope, ref Guid riid,
        [MarshalAs(UnmanagedType.IUnknown)] out object ppUnk);
}

[ComImport, Guid("39c13a54-011e-11d0-9675-0020afd8adb3"),
 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IOPCItemMgt
{
    void AddItems(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] OPCITEMDEF[] pItemArray,
        out IntPtr ppAddResults, out IntPtr ppErrors);

    void ValidateItems(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] OPCITEMDEF[] pItemArray,
        [MarshalAs(UnmanagedType.Bool)] bool bBlobUpdate,
        out IntPtr ppValidationResults, out IntPtr ppErrors);

    void RemoveItems(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] int[] phServer,
        out IntPtr ppErrors);

    void SetActiveState(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] int[] phServer,
        [MarshalAs(UnmanagedType.Bool)] bool bActive,
        out IntPtr ppErrors);

    void SetClientHandles(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] int[] phServer,
        [MarshalAs(UnmanagedType.LPArray)] int[] phClient,
        out IntPtr ppErrors);

    void SetDatatypes(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] int[] phServer,
        [MarshalAs(UnmanagedType.LPArray)] short[] pRequestedDatatypes,
        out IntPtr ppErrors);

    void CreateEnumerator(ref Guid riid,
        [MarshalAs(UnmanagedType.IUnknown)] out object ppUnk);
}

[ComImport, Guid("39c13a52-011e-11d0-9675-0020afd8adb3"),
 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IOPCSyncIO
{
    void Read(int dwSource, int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] int[] phServer,
        out IntPtr ppItemValues, out IntPtr ppErrors);

    void Write(int dwCount,
        [MarshalAs(UnmanagedType.LPArray)] int[] phServer,
        [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.Struct)] object[] pItemValues,
        out IntPtr ppErrors);
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct OPCITEMDEF
{
    [MarshalAs(UnmanagedType.LPWStr)] public string szAccessPath;
    [MarshalAs(UnmanagedType.LPWStr)] public string szItemID;
    [MarshalAs(UnmanagedType.Bool)] public bool bActive;
    public int hClient;
    public int dwBlobSize;
    public IntPtr pBlob;
    public short vtRequestedDataType;
    public short wReserved;
}

[StructLayout(LayoutKind.Sequential)]
internal struct OPCITEMRESULT
{
    public int hServer;
    public short vtCanonicalDataType;
    public short wReserved;
    public int dwAccessRights;
    public int dwBlobSize;
    public IntPtr pBlob;
}

[StructLayout(LayoutKind.Sequential)]
internal struct OPCITEMSTATE
{
    public int hClient;
    public FILETIME ftTimeStamp;
    public short wQuality;
    public short wReserved;
    [MarshalAs(UnmanagedType.Struct)] public object vDataValue;
}