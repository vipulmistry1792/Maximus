
////using Maximus.Application.Pipeline;
////using Maximus.Application.Resolvers;
////using Maximus.Configuration;
////using Maximus.Core.Abstractions;
////using Maximus.Core.Domain;
////using Maximus.Core.Enums;
////using Microsoft.Extensions.Logging;
////using System.Collections.Concurrent;

////namespace Maximus.Infrastructure.Opc;

/////// <summary>
/////// Owns one IOpcProvider per configured server, wires ValueChanged into the background
/////// queue (with server-side deadband), tracks per-device status/last-seen for the
/////// watchdog, and performs automatic reconnect with exponential backoff when a provider
/////// drops. Supports many servers, PLCs and devices concurrently.
///////
/////// ============================================================================
///////  REVISION 2026-07-23 — ENQUEUE ORDER AND LOST READINGS
/////// ============================================================================
/////// <para><b>OnValue used fire-and-forget enqueue:</b> <c>_ = _queue.EnqueueAsync(reading, ct)
/////// .AsTask();</c>. The queue is a bounded channel with FullMode = Wait, so under backpressure
/////// WriteAsync returns an INCOMPLETE task. Discarding it has three effects, all of which matter for
/////// batch-record integrity:</para>
///////
/////// <list type="number">
///////   <item><description><b>Order is not preserved.</b> Several pending writes complete in whatever
///////   order the channel frees space, so a trigger tag's 0 and its following 1 can be enqueued the
///////   wrong way round. The mapping sink detects a batch-end by a rising edge; inverted order turns a
///////   real batch into no batch.</description></item>
///////   <item><description><b>Failures are invisible.</b> If the write faults (channel completed
///////   during shutdown, or cancellation), the exception lands on a discarded task and is never
///////   observed — the reading vanishes with no log line at all.</description></item>
///////   <item><description><b>Backpressure stops working.</b> FullMode = Wait is supposed to slow the
///////   producer down; discarding the task means the poll loop keeps producing while an unbounded
///////   number of pending writes pile up on the thread pool.</description></item>
/////// </list>
///////
/////// <para>The fix keeps the handler synchronous (it is invoked from the provider's callback /
/////// STA pump, which must not be made async) but enqueues with TryWrite, which is both synchronous
/////// and order-preserving. Only when the channel is genuinely full does it fall back to a bounded
/////// blocking wait, and a reading that still cannot be queued is now logged as an ERROR rather than
/////// disappearing.</para>
/////// </summary>
////public sealed class OpcConnectionManager : IAsyncDisposable, ITagWriter
////{
////    private readonly IOpcProviderFactory _factory;
////    private readonly IBackgroundTaskQueue _queue;
////    private readonly IMetrics _metrics;
////    private readonly DeadbandFilter _deadband;
////    private readonly ILogger<OpcConnectionManager> _log;

////    private readonly Dictionary<string, IOpcProvider> _providers = new();
////    private readonly Dictionary<string, OpcServerOptions> _serverOptions = new();
////    private readonly Dictionary<string, DateTimeOffset> _lastSeen = new();
////    private readonly Dictionary<string, DeviceStatus> _deviceStatus = new();
////    private readonly ConcurrentDictionary<string, TagReading> _latestValues =
////    new(StringComparer.OrdinalIgnoreCase);
////    private readonly object _sync = new();

////    /// <summary>Rate-limits the "queue full" error so a sustained stall cannot flood the log.</summary>
////    private DateTimeOffset _lastQueueWarn = DateTimeOffset.MinValue;
////    private long _droppedReadings;

////    public OpcConnectionManager(IOpcProviderFactory factory, IBackgroundTaskQueue queue,
////        IMetrics metrics, DeadbandFilter deadband, ILogger<OpcConnectionManager> log)
////    { _factory = factory; _queue = queue; _metrics = metrics; _deadband = deadband; _log = log; }

////    public IReadOnlyDictionary<string, DateTimeOffset> LastSeen { get { lock (_sync) return new Dictionary<string, DateTimeOffset>(_lastSeen); } }
////    public IReadOnlyDictionary<string, DeviceStatus> DeviceStatuses { get { lock (_sync) return new Dictionary<string, DeviceStatus>(_deviceStatus); } }

////    /// <summary>Total readings that could not be queued since start. Surfaced by the health check.</summary>
////    public long DroppedReadings => Interlocked.Read(ref _droppedReadings);

////    /// <summary>Start (or restart, on hot reload) all enabled servers from configuration.</summary>
////    public async Task StartAsync(CcsOptions options, CancellationToken ct)
////    {
////        await StopAllAsync();
////        foreach (var server in options.OpcServers.Where(s => s.Enabled))
////        {
////            _serverOptions[server.ServerId] = server;
////            await StartServerAsync(server, options.Service.SimulationMode, ct);
////        }
////    }

////    private async Task StartServerAsync(OpcServerOptions server, bool globalSim, CancellationToken ct,
////        bool fromReconnect = false)
////    {
////        var descriptor = new OpcServerDescriptor(server.ServerId, server.Protocol, server.EndpointUrl,
////            server.Username, server.Password, server.UseSecurity, server.ReconnectDelayMs, server.PollIntervalMs);

////        var provider = _factory.Create(descriptor);
////        provider.ValueChanged += (_, reading) => OnValue(server, reading, ct);
////        provider.StatusChanged += (_, status) => OnStatus(server.ServerId, status, ct);

////        lock (_sync) _providers[server.ServerId] = provider;

////        var tags = MonitoredTagResolver.Resolve(server);
////        foreach (var tag in tags)
////        {
////            //_log.LogInformation(
////            //    "Tag={Tag}, Mode={Mode}, NodeId={NodeId}",
////            //    tag.TagName,
////            //    tag.Mode,
////            //    tag.NodeId);
////        }
////        try
////        {
////            await provider.ConnectAsync(ct);
////            if (tags.Any(t => t.Mode == AcquisitionMode.Subscription))
////                await provider.SubscribeAsync(tags.Where(t => t.Mode == AcquisitionMode.Subscription).ToList(), ct);

////            var pollTags = tags.Where(t => t.Mode == AcquisitionMode.Polling).ToList();
////            if (pollTags.Count > 0)
////            {
////                // Observed so a fault in the poll loop is logged rather than swallowed by the
////                // unobserved-task handler.
////                _ = PollLoopAsync(server, provider, pollTags, ct)
////                    .ContinueWith(t => _log.LogError(t.Exception, "Poll loop for {Server} terminated.", server.ServerId),
////                        TaskContinuationOptions.OnlyOnFaulted);
////            }
////        }
////        catch (Exception ex)
////        {
////            // Only START a reconnect loop from the initial attempt. When we are already inside the
////            // loop, rethrow: otherwise every failure spawned a FRESH loop with attempt reset to 0,
////            // so the counter stuck at "attempt 1" forever and the exponential backoff never grew.
////            _log.LogError(ex, "Server {Server} failed to start.", server.ServerId);
////            if (fromReconnect) throw;

////            _log.LogInformation("Scheduling reconnect for {Server}.", server.ServerId);
////            _ = ReconnectLoopAsync(server, ct);
////        }
////    }

////    private void OnValue(OpcServerOptions server, TagReading reading, CancellationToken ct)
////    {
////        _latestValues[reading.TagName] = reading;
////        if (reading.Quality == Quality.Good)
////        {
////            //_log.LogDebug("READ OPC: Tag={Tag}, Value={Value}, Quality={Quality}, Status={Status}",
////            //    reading.TagName, reading.Value, reading.Quality, reading.Status);
////        }
////        else
////        {
////            // Warn once every 30s per tag so a broken PLC doesn't flood the log.
////            _log.LogWarning("READ OPC BAD: Tag={Tag}, Quality={Quality}, Status={Status}, NodeId={NodeId}",
////                reading.TagName, reading.Quality, reading.Status, reading.TagName);
////        }
////        lock (_sync)
////        {
////            _lastSeen[reading.DeviceId] = DateTimeOffset.UtcNow;
////        }

////        _metrics.IncReadings(1);

////        var db = server.Devices.SelectMany(d => d.Tags)
////            .FirstOrDefault(t => t.TagName == reading.TagName)?.Deadband ?? 0;

////        if (!_deadband.ShouldForward(reading, db))
////            return;

////        Enqueue(reading, ct);
////        _metrics.RecordQueueDepth(_queue.Count);
////    }
////    //public bool TryGetLatestValue(string tagKey, out TagReading reading)
////    //{
////    //    return _latestValues.TryGetValue(tagKey, out reading);
////    //}
////    public bool TryGetLatestValue(string tagKey, out TagReading reading)
////    {
////        // Exact lookup
////        if (_latestValues.TryGetValue(tagKey, out reading))
////            return true;

////        // Match by suffix (last part of the tag name)
////        foreach (var kv in _latestValues)
////        {
////            var key = kv.Key;

////            var bare = key.Contains('.')
////                ? key[(key.LastIndexOf('.') + 1)..]
////                : key;

////            if (bare.Equals(tagKey, StringComparison.OrdinalIgnoreCase))
////            {
////                reading = kv.Value;
////                return true;
////            }
////        }

////        reading = default!;
////        return false;
////    }
////    /// <summary>
////    /// Order-preserving enqueue. TryWrite is synchronous, so readings enter the channel in exactly
////    /// the order the provider raised them — which is what makes rising-edge detection in
////    /// DynamicMappingSink trustworthy. Only a genuinely full channel takes the slow path.
////    /// </summary>
////    private void Enqueue(TagReading reading, CancellationToken ct)
////    {
////        if (_queue.TryEnqueue(reading)) return;

////        // Channel is full: apply real backpressure on this thread rather than spawning an
////        // unbounded pile of pending writes. Bounded so a wedged consumer cannot hang acquisition.
////        try
////        {
////            // Wait(int, CancellationToken) is the overload available on every target framework.
////            var wrote = _queue.EnqueueAsync(reading, ct).AsTask().Wait(5000, ct);
////            if (wrote) return;
////        }
////        catch (OperationCanceledException) { return; }
////        catch (Exception ex)
////        {
////            _log.LogError(ex, "Enqueue of {Tag} failed.", reading.TagName);
////        }

////        Interlocked.Increment(ref _droppedReadings);

////        var now = DateTimeOffset.UtcNow;
////        if (now - _lastQueueWarn > TimeSpan.FromSeconds(30))
////        {
////            _lastQueueWarn = now;
////            _log.LogError("Acquisition queue is saturated (depth {Depth}); reading for {Tag} was DROPPED. " +
////                          "Total dropped since start: {Dropped}. The database sink is not keeping up.",
////                          _queue.Count, reading.TagName, Interlocked.Read(ref _droppedReadings));
////        }
////    }

////    private void OnStatus(string serverId, DeviceStatus status, CancellationToken ct)
////    {
////        lock (_sync) _deviceStatus[serverId] = status;
////        _metrics.SetDeviceStatus(serverId, status);
////        if (status is Core.Enums.DeviceStatus.Offline or Core.Enums.DeviceStatus.Faulted)
////        {
////            if (_serverOptions.TryGetValue(serverId, out var server))
////                _ = ReconnectLoopAsync(server, ct);
////        }
////    }

////    private async Task PollLoopAsync(OpcServerOptions server, IOpcProvider provider, IReadOnlyList<MonitoredTag> tags, CancellationToken ct)
////    {
////        while (!ct.IsCancellationRequested && provider.Status == Core.Enums.DeviceStatus.Online)
////        {
////            try
////            {
////                //var readings = await provider.ReadAsync(tags, ct);
////                //foreach (var r in readings) OnValue(server, r, ct);
////                var readings = await provider.ReadAsync(tags, ct);

////                _log.LogInformation(
////                    "Poll returned {Count} readings",
////                    readings.Count);

////                foreach (var r in readings)
////                {
////                    //_log.LogInformation(
////                    //    "POLL READ: {Tag} = {Value}",
////                    //    r.TagName,
////                    //    r.Value);

////                    OnValue(server, r, ct);
////                }
////            }
////            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
////            catch (Exception ex) { _log.LogWarning(ex, "Poll error on {Server}", server.ServerId); }

////            try { await Task.Delay(server.PollIntervalMs, ct); }
////            catch (OperationCanceledException) { break; }
////        }
////    }

////    /// <summary>Servers with a reconnect loop already running — stops duplicate loops piling up.</summary>
////    private readonly HashSet<string> _reconnecting = new();

////    private async Task ReconnectLoopAsync(OpcServerOptions server, CancellationToken ct)
////    {
////        lock (_sync)
////        {
////            if (!_reconnecting.Add(server.ServerId)) return;   // a loop is already running
////        }

////        var attempt = 0;
////        try
////        {
////            while (!ct.IsCancellationRequested)
////            {
////                attempt++;
////                var delay = Math.Min(60_000, server.ReconnectDelayMs * Math.Pow(1.5, Math.Min(attempt, 10)));
////                await Task.Delay(TimeSpan.FromMilliseconds(delay), ct);

////                IOpcProvider? provider;
////                lock (_sync) _providers.TryGetValue(server.ServerId, out provider);
////                if (provider is null) return;
////                if (await provider.PingAsync(ct)) return;      // recovered on its own

////                try
////                {
////                    _log.LogInformation("Reconnect attempt {Attempt} for {Server} (next retry in {Delay:F0}s)",
////                        attempt, server.ServerId, delay / 1000);

////                    await StartServerAsync(server, false, ct, fromReconnect: true);

////                    _log.LogInformation("Server {Server} reconnected after {Attempt} attempt(s).",
////                        server.ServerId, attempt);
////                    return;                                    // success — leave the loop
////                }
////                catch (Exception ex)
////                {
////                    // Log the message only, not the full stack, on every retry — a permanently
////                    // misconfigured server would otherwise fill the log with identical traces.
////                    if (attempt == 1 || attempt % 10 == 0)
////                        _log.LogError(ex, "Reconnect {Attempt} failed for {Server}.", attempt, server.ServerId);
////                    else
////                        _log.LogWarning("Reconnect {Attempt} failed for {Server}: {Message}",
////                            attempt, server.ServerId, ex.Message);
////                }
////            }
////        }
////        catch (OperationCanceledException) { /* shutting down */ }
////        finally
////        {
////            lock (_sync) _reconnecting.Remove(server.ServerId);
////        }
////    }

////    /// <summary>
////    /// ITagWriter: write a value back to a tag by TagKey ("Maximus.StartTimeActionSummary").
////    /// Resolves which server owns the tag and what its address is, from the running config.
////    /// </summary>
////    public async Task WriteAsync(string tagKey, object? value, CancellationToken ct)
////    {
////        var bare = tagKey.Contains('.') ? tagKey[(tagKey.LastIndexOf('.') + 1)..] : tagKey;

////        foreach (var (serverId, server) in _serverOptions)
////        {
////            var tag = server.Devices.SelectMany(d => d.Tags)
////                .FirstOrDefault(t => t.TagName.Equals(bare, StringComparison.OrdinalIgnoreCase));
////            if (tag is null) continue;

////            IOpcProvider? provider;
////            lock (_sync) _providers.TryGetValue(serverId, out provider);
////            if (provider is null)
////                throw new InvalidOperationException($"Server '{serverId}' is not connected; cannot write {tagKey}.");

////            await provider.WriteAsync(tag.NodeId, value, ct);
////            _log.LogInformation("Wrote {Value} to {TagKey} ({NodeId}) on {Server}", value, tagKey, tag.NodeId, serverId);
////            return;
////        }
////        throw new InvalidOperationException($"Tag '{tagKey}' is not configured on any enabled server; cannot write.");
////    }
////    //public async Task WriteAsync(
////    //    string targetServerId,
////    //    string tagKey,
////    //    object? value,
////    //    CancellationToken ct)
////    //{
////    //    OpcServerOptions? server;

////    //    lock (_sync)
////    //    {
////    //        _serverOptions.TryGetValue(
////    //            targetServerId,
////    //            out server);
////    //    }

////    //    if (server is null)
////    //    {
////    //        throw new InvalidOperationException(
////    //            $"Server '{targetServerId}' is not configured.");
////    //    }

////    //    var tag = server.Devices
////    //        .SelectMany(d => d.Tags)
////    //        .FirstOrDefault(t =>
////    //            t.TagName.Equals(
////    //                tagKey,
////    //                StringComparison.OrdinalIgnoreCase));

////    //    if (tag is null)
////    //    {
////    //        throw new InvalidOperationException(
////    //            $"Tag '{tagKey}' is not configured on " +
////    //            $"server '{targetServerId}'.");
////    //    }

////    //    IOpcProvider? provider;

////    //    lock (_sync)
////    //    {
////    //        _providers.TryGetValue(
////    //            targetServerId,
////    //            out provider);
////    //    }

////    //    if (provider is null)
////    //    {
////    //        throw new InvalidOperationException(
////    //            $"Server '{targetServerId}' is not connected.");
////    //    }

////    //    await provider.WriteAsync(
////    //        tag.NodeId,
////    //        value,
////    //        ct);

////    //    _log.LogInformation(
////    //        "Connection alarm write: " +
////    //        "{ServerId}.{TagName} ({NodeId}) = {Value}",
////    //        targetServerId,
////    //        tagKey,
////    //        tag.NodeId,
////    //        value);
////    //}
////    public async Task WriteAsync(
////     string targetServerId,
////     string tagKey,
////     object? value,
////     CancellationToken ct)
////    {
////        if (!TryGetServer(
////                targetServerId,
////                out var actualServerId,
////                out var server) ||
////            server is null)
////        {
////            throw new InvalidOperationException(
////                $"Server '{targetServerId}' is not configured.");
////        }

////        var tag = server.Devices
////            .SelectMany(d => d.Tags)
////            .FirstOrDefault(t =>
////                t.TagName.Equals(
////                    tagKey,
////                    StringComparison.OrdinalIgnoreCase));

////        if (tag is null)
////        {
////            throw new InvalidOperationException(
////                $"Tag '{tagKey}' is not configured on " +
////                $"server '{actualServerId}'.");
////        }

////        IOpcProvider? provider;

////        lock (_sync)
////        {
////            _providers.TryGetValue(
////                actualServerId,
////                out provider);
////        }

////        if (provider is null)
////        {
////            throw new InvalidOperationException(
////                $"Server '{actualServerId}' is not connected.");
////        }

////        await provider.WriteAsync(
////            tag.NodeId,
////            value,
////            ct);

////        _log.LogInformation(
////            "Connection alarm write: " +
////            "{ServerId}.{TagName} ({NodeId}) = {Value}",
////            actualServerId,
////            tagKey,
////            tag.NodeId,
////            value);
////    }
////    private static string NormalizeServerId(string value)
////    {
////        return value
////            .Trim()
////            .Replace("_", "-", StringComparison.OrdinalIgnoreCase);
////    }

////    private bool TryGetServer(
////        string requestedServerId,
////        out string actualServerId,
////        out OpcServerOptions? server)
////    {
////        var normalized = NormalizeServerId(requestedServerId);

////        lock (_sync)
////        {
////            foreach (var pair in _serverOptions)
////            {
////                if (NormalizeServerId(pair.Key)
////                    .Equals(normalized, StringComparison.OrdinalIgnoreCase))
////                {
////                    actualServerId = pair.Key;
////                    server = pair.Value;
////                    return true;
////                }
////            }
////        }

////        actualServerId = requestedServerId;
////        server = null;
////        return false;
////    }
////    public async Task StopAllAsync()
////    {
////        List<IOpcProvider> providers;
////        lock (_sync) { providers = _providers.Values.ToList(); _providers.Clear(); }
////        foreach (var p in providers) { try { await p.DisposeAsync(); } catch { /* best effort */ } }
////    }

////    public async ValueTask DisposeAsync() => await StopAllAsync();
////}

//using Maximus.Application.Pipeline;
//using Maximus.Application.Resolvers;
//using Maximus.Configuration;
//using Maximus.Core.Abstractions;
//using Maximus.Core.Domain;
//using Maximus.Core.Enums;
//using Microsoft.Extensions.Logging;
//using System.Collections.Concurrent;

//namespace Maximus.Infrastructure.Opc;

///// <summary>
///// Owns one IOpcProvider per configured server, wires ValueChanged into the background
///// queue (with server-side deadband), tracks per-device status/last-seen for the
///// watchdog, and performs automatic reconnect with exponential backoff when a provider
///// drops. Supports many servers, PLCs and devices concurrently.
/////
///// ============================================================================
/////  REVISION 2026-07-23 — ENQUEUE ORDER AND LOST READINGS
///// ============================================================================
///// <para><b>OnValue used fire-and-forget enqueue:</b> <c>_ = _queue.EnqueueAsync(reading, ct)
///// .AsTask();</c>. The queue is a bounded channel with FullMode = Wait, so under backpressure
///// WriteAsync returns an INCOMPLETE task. Discarding it has three effects, all of which matter for
///// batch-record integrity:</para>
/////
///// <list type="number">
/////   <item><description><b>Order is not preserved.</b> Several pending writes complete in whatever
/////   order the channel frees space, so a trigger tag's 0 and its following 1 can be enqueued the
/////   wrong way round. The mapping sink detects a batch-end by a rising edge; inverted order turns a
/////   real batch into no batch.</description></item>
/////   <item><description><b>Failures are invisible.</b> If the write faults (channel completed
/////   during shutdown, or cancellation), the exception lands on a discarded task and is never
/////   observed — the reading vanishes with no log line at all.</description></item>
/////   <item><description><b>Backpressure stops working.</b> FullMode = Wait is supposed to slow the
/////   producer down; discarding the task means the poll loop keeps producing while an unbounded
/////   number of pending writes pile up on the thread pool.</description></item>
///// </list>
/////
///// <para>The fix keeps the handler synchronous (it is invoked from the provider's callback /
///// STA pump, which must not be made async) but enqueues with TryWrite, which is both synchronous
///// and order-preserving. Only when the channel is genuinely full does it fall back to a bounded
///// blocking wait, and a reading that still cannot be queued is now logged as an ERROR rather than
///// disappearing.</para>
///// </summary>
//public sealed class OpcConnectionManager : IAsyncDisposable, ITagWriter
//{
//    private readonly IOpcProviderFactory _factory;
//    private readonly IBackgroundTaskQueue _queue;
//    private readonly IMetrics _metrics;
//    private readonly DeadbandFilter _deadband;
//    private readonly ILogger<OpcConnectionManager> _log;

//    private readonly Dictionary<string, IOpcProvider> _providers = new();
//    private readonly Dictionary<string, OpcServerOptions> _serverOptions = new();
//    private readonly Dictionary<string, DateTimeOffset> _lastSeen = new();
//    private readonly Dictionary<string, DeviceStatus> _deviceStatus = new();
//    private readonly ConcurrentDictionary<string, TagReading> _latestValues =
//    new(StringComparer.OrdinalIgnoreCase);
//    private readonly object _sync = new();

//    /// <summary>Rate-limits the "queue full" error so a sustained stall cannot flood the log.</summary>
//    private DateTimeOffset _lastQueueWarn = DateTimeOffset.MinValue;
//    private long _droppedReadings;

//    public OpcConnectionManager(IOpcProviderFactory factory, IBackgroundTaskQueue queue,
//        IMetrics metrics, DeadbandFilter deadband, ILogger<OpcConnectionManager> log)
//    { _factory = factory; _queue = queue; _metrics = metrics; _deadband = deadband; _log = log; }

//    public IReadOnlyDictionary<string, DateTimeOffset> LastSeen { get { lock (_sync) return new Dictionary<string, DateTimeOffset>(_lastSeen); } }
//    public IReadOnlyDictionary<string, DeviceStatus> DeviceStatuses { get { lock (_sync) return new Dictionary<string, DeviceStatus>(_deviceStatus); } }

//    /// <summary>Total readings that could not be queued since start. Surfaced by the health check.</summary>
//    public long DroppedReadings => Interlocked.Read(ref _droppedReadings);

//    /// <summary>Start (or restart, on hot reload) all enabled servers from configuration.</summary>
//    public async Task StartAsync(CcsOptions options, CancellationToken ct)
//    {
//        await StopAllAsync();
//        foreach (var server in options.OpcServers.Where(s => s.Enabled))
//        {
//            _serverOptions[server.ServerId] = server;
//            await StartServerAsync(server, options.Service.SimulationMode, ct);
//        }
//    }

//    private async Task StartServerAsync(OpcServerOptions server, bool globalSim, CancellationToken ct,
//        bool fromReconnect = false)
//    {
//        var descriptor = new OpcServerDescriptor(server.ServerId, server.Protocol, server.EndpointUrl,
//            server.Username, server.Password, server.UseSecurity, server.ReconnectDelayMs, server.PollIntervalMs);

//        var provider = _factory.Create(descriptor);
//        provider.ValueChanged += (_, reading) => OnValue(server, reading, ct);
//        provider.StatusChanged += (_, status) => OnStatus(server.ServerId, status, ct);

//        lock (_sync) _providers[server.ServerId] = provider;

//        var tags = MonitoredTagResolver.Resolve(server);
//        foreach (var tag in tags)
//        {
//            //_log.LogInformation(
//            //    "Tag={Tag}, Mode={Mode}, NodeId={NodeId}",
//            //    tag.TagName,
//            //    tag.Mode,
//            //    tag.NodeId);
//        }
//        try
//        {
//            await provider.ConnectAsync(ct);
//            if (tags.Any(t => t.Mode == AcquisitionMode.Subscription))
//                await provider.SubscribeAsync(tags.Where(t => t.Mode == AcquisitionMode.Subscription).ToList(), ct);

//            var pollTags = tags.Where(t => t.Mode == AcquisitionMode.Polling).ToList();
//            if (pollTags.Count > 0)
//            {
//                // Observed so a fault in the poll loop is logged rather than swallowed by the
//                // unobserved-task handler.
//                _ = PollLoopAsync(server, provider, pollTags, ct)
//                    .ContinueWith(t => _log.LogError(t.Exception, "Poll loop for {Server} terminated.", server.ServerId),
//                        TaskContinuationOptions.OnlyOnFaulted);
//            }
//        }
//        catch (Exception ex)
//        {
//            _log.LogError(
//                ex,
//                "Server {Server} failed to start.",
//                server.ServerId);

//            if (fromReconnect)
//            {
//                // ReconnectLoopAsync owns the retry.
//                throw;
//            }

//            _log.LogWarning(
//                "Initial connection failed for {Server}. " +
//                "Automatic reconnect will be scheduled.",
//                server.ServerId);

//            _ = ReconnectLoopAsync(server, ct);
//        }
//        //catch (Exception ex)
//        //{
//        //    _log.LogError(
//        //        ex,
//        //        "Server {Server} failed to start.",
//        //        server.ServerId);

//        //    if (fromReconnect)
//        //        throw;

//        //    _log.LogInformation(
//        //        "Scheduling reconnect for {Server}.",
//        //        server.ServerId);

//        //    _ = ReconnectLoopAsync(server, ct);
//        //}
//    }

//    private void OnValue(OpcServerOptions server, TagReading reading, CancellationToken ct)
//    {
//        _latestValues[reading.TagName] = reading;
//        if (reading.Quality == Quality.Good)
//        {
//            //_log.LogDebug("READ OPC: Tag={Tag}, Value={Value}, Quality={Quality}, Status={Status}",
//            //    reading.TagName, reading.Value, reading.Quality, reading.Status);
//        }
//        else
//        {
//            // Warn once every 30s per tag so a broken PLC doesn't flood the log.
//            _log.LogWarning("READ OPC BAD: Tag={Tag}, Quality={Quality}, Status={Status}, NodeId={NodeId}",
//                reading.TagName, reading.Quality, reading.Status, reading.TagName);
//        }
//        lock (_sync)
//        {
//            _lastSeen[reading.DeviceId] = DateTimeOffset.UtcNow;
//        }

//        _metrics.IncReadings(1);

//        var db = server.Devices.SelectMany(d => d.Tags)
//            .FirstOrDefault(t => t.TagName == reading.TagName)?.Deadband ?? 0;

//        if (!_deadband.ShouldForward(reading, db))
//            return;

//        Enqueue(reading, ct);
//        _metrics.RecordQueueDepth(_queue.Count);
//    }
//    //public bool TryGetLatestValue(string tagKey, out TagReading reading)
//    //{
//    //    return _latestValues.TryGetValue(tagKey, out reading);
//    //}
//    public bool TryGetLatestValue(string tagKey, out TagReading reading)
//    {
//        // Exact lookup
//        if (_latestValues.TryGetValue(tagKey, out reading))
//            return true;

//        // Match by suffix (last part of the tag name)
//        foreach (var kv in _latestValues)
//        {
//            var key = kv.Key;

//            var bare = key.Contains('.')
//                ? key[(key.LastIndexOf('.') + 1)..]
//                : key;

//            if (bare.Equals(tagKey, StringComparison.OrdinalIgnoreCase))
//            {
//                reading = kv.Value;
//                return true;
//            }
//        }

//        reading = default!;
//        return false;
//    }
//    /// <summary>
//    /// Order-preserving enqueue. TryWrite is synchronous, so readings enter the channel in exactly
//    /// the order the provider raised them — which is what makes rising-edge detection in
//    /// DynamicMappingSink trustworthy. Only a genuinely full channel takes the slow path.
//    /// </summary>
//    private void Enqueue(TagReading reading, CancellationToken ct)
//    {
//        if (_queue.TryEnqueue(reading)) return;

//        // Channel is full: apply real backpressure on this thread rather than spawning an
//        // unbounded pile of pending writes. Bounded so a wedged consumer cannot hang acquisition.
//        try
//        {
//            // Wait(int, CancellationToken) is the overload available on every target framework.
//            var wrote = _queue.EnqueueAsync(reading, ct).AsTask().Wait(5000, ct);
//            if (wrote) return;
//        }
//        catch (OperationCanceledException) { return; }
//        catch (Exception ex)
//        {
//            _log.LogError(ex, "Enqueue of {Tag} failed.", reading.TagName);
//        }

//        Interlocked.Increment(ref _droppedReadings);

//        var now = DateTimeOffset.UtcNow;
//        if (now - _lastQueueWarn > TimeSpan.FromSeconds(30))
//        {
//            _lastQueueWarn = now;
//            _log.LogError("Acquisition queue is saturated (depth {Depth}); reading for {Tag} was DROPPED. " +
//                          "Total dropped since start: {Dropped}. The database sink is not keeping up.",
//                          _queue.Count, reading.TagName, Interlocked.Read(ref _droppedReadings));
//        }
//    }

//    //private void OnStatus(string serverId, DeviceStatus status, CancellationToken ct)
//    //{
//    //    lock (_sync) _deviceStatus[serverId] = status;
//    //    _metrics.SetDeviceStatus(serverId, status);
//    //    if (status is Core.Enums.DeviceStatus.Offline or Core.Enums.DeviceStatus.Faulted)
//    //    {
//    //        if (_serverOptions.TryGetValue(serverId, out var server))
//    //            _ = ReconnectLoopAsync(server, ct);
//    //    }
//    //}
//    private void OnStatus(
//        string serverId,
//        DeviceStatus status,
//        CancellationToken ct)
//    {
//        lock (_sync)
//            _deviceStatus[serverId] = status;

//        _metrics.SetDeviceStatus(serverId, status);

//        if (status is DeviceStatus.Offline or DeviceStatus.Faulted)
//        {
//            if (_serverOptions.TryGetValue(serverId, out var server))
//            {
//                _log.LogWarning(
//                    "Communication lost for {ServerId}. Status={Status}. " +
//                    "Automatic reconnect will start.",
//                    serverId,
//                    status);

//                _ = ReconnectLoopAsync(server, ct);
//            }
//        }
//    }
//    private async Task PollLoopAsync(OpcServerOptions server, IOpcProvider provider, IReadOnlyList<MonitoredTag> tags, CancellationToken ct)
//    {
//        while (!ct.IsCancellationRequested && provider.Status == Core.Enums.DeviceStatus.Online)
//        {
//            try
//            {
//                //var readings = await provider.ReadAsync(tags, ct);
//                //foreach (var r in readings) OnValue(server, r, ct);
//                var readings = await provider.ReadAsync(tags, ct);

//                _log.LogInformation(
//                    "Poll returned {Count} readings",
//                    readings.Count);

//                foreach (var r in readings)
//                {
//                    //_log.LogInformation(
//                    //    "POLL READ: {Tag} = {Value}",
//                    //    r.TagName,
//                    //    r.Value);

//                    OnValue(server, r, ct);
//                }
//            }
//            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
//            catch (Exception ex) { _log.LogWarning(ex, "Poll error on {Server}", server.ServerId); }

//            try { await Task.Delay(server.PollIntervalMs, ct); }
//            catch (OperationCanceledException) { break; }
//        }
//    }

//    /// <summary>Servers with a reconnect loop already running — stops duplicate loops piling up.</summary>
//    private readonly HashSet<string> _reconnecting = new();

//    //private async Task ReconnectLoopAsync(OpcServerOptions server, CancellationToken ct)
//    //{
//    //    lock (_sync)
//    //    {
//    //        if (!_reconnecting.Add(server.ServerId)) return;   // a loop is already running
//    //    }

//    //    var attempt = 0;
//    //    try
//    //    {
//    //        while (!ct.IsCancellationRequested)
//    //        {
//    //            attempt++;
//    //            var delay = Math.Min(60_000, server.ReconnectDelayMs * Math.Pow(1.5, Math.Min(attempt, 10)));
//    //            await Task.Delay(TimeSpan.FromMilliseconds(delay), ct);

//    //            IOpcProvider? provider;
//    //            lock (_sync) _providers.TryGetValue(server.ServerId, out provider);
//    //            if (provider is null) return;
//    //            if (await provider.PingAsync(ct)) return;      // recovered on its own

//    //            try
//    //            {
//    //                _log.LogInformation("Reconnect attempt {Attempt} for {Server} (next retry in {Delay:F0}s)",
//    //                    attempt, server.ServerId, delay / 1000);

//    //                await StartServerAsync(server, false, ct, fromReconnect: true);

//    //                _log.LogInformation("Server {Server} reconnected after {Attempt} attempt(s).",
//    //                    server.ServerId, attempt);
//    //                return;                                    // success — leave the loop
//    //            }
//    //            catch (Exception ex)
//    //            {
//    //                // Log the message only, not the full stack, on every retry — a permanently
//    //                // misconfigured server would otherwise fill the log with identical traces.
//    //                if (attempt == 1 || attempt % 10 == 0)
//    //                    _log.LogError(ex, "Reconnect {Attempt} failed for {Server}.", attempt, server.ServerId);
//    //                else
//    //                    _log.LogWarning("Reconnect {Attempt} failed for {Server}: {Message}",
//    //                        attempt, server.ServerId, ex.Message);
//    //            }
//    //        }
//    //    }
//    //    catch (OperationCanceledException) { /* shutting down */ }
//    //    finally
//    //    {
//    //        lock (_sync) _reconnecting.Remove(server.ServerId);
//    //    }
//    //}
//    //private async Task ReconnectLoopAsync(
//    //   OpcServerOptions server,
//    //   CancellationToken ct)
//    //{
//    //    lock (_sync)
//    //    {
//    //        if (!_reconnecting.Add(server.ServerId))
//    //            return;
//    //    }

//    //    var attempt = 0;

//    //    try
//    //    {
//    //        while (!ct.IsCancellationRequested)
//    //        {
//    //            attempt++;

//    //            var delayMs = Math.Min(
//    //                60_000,
//    //                server.ReconnectDelayMs *
//    //                Math.Pow(1.5, Math.Min(attempt - 1, 10)));

//    //            _log.LogWarning(
//    //                "Server {Server} is offline/faulted. " +
//    //                "S7/OPC automatic reconnect attempt {Attempt} in {Delay:F1}s.",
//    //                server.ServerId,
//    //                attempt,
//    //                delayMs / 1000.0);

//    //            await Task.Delay(
//    //                TimeSpan.FromMilliseconds(delayMs),
//    //                ct);

//    //            if (ct.IsCancellationRequested)
//    //                break;

//    //            try
//    //            {
//    //                // Get and remove the failed provider.
//    //                IOpcProvider? oldProvider;

//    //                lock (_sync)
//    //                {
//    //                    _providers.TryGetValue(
//    //                        server.ServerId,
//    //                        out oldProvider);

//    //                    _providers.Remove(server.ServerId);
//    //                }

//    //                // Completely dispose the old S7/DA connection.
//    //                if (oldProvider is not null)
//    //                {
//    //                    try
//    //                    {
//    //                        await oldProvider.DisposeAsync();
//    //                    }
//    //                    catch (Exception ex)
//    //                    {
//    //                        _log.LogWarning(
//    //                            ex,
//    //                            "Error disposing failed provider {Server}.",
//    //                            server.ServerId);
//    //                    }
//    //                }

//    //                _log.LogInformation(
//    //                    "Creating new {Protocol} provider for {Server}.",
//    //                    server.Protocol,
//    //                    server.ServerId);

//    //                // This performs:
//    //                // ConnectAsync()
//    //                // SubscribeAsync()
//    //                // PollLoopAsync()
//    //                await StartServerAsync(
//    //                    server,
//    //                    globalSim: false,
//    //                    ct,
//    //                    fromReconnect: true);

//    //                // Verify the newly-created provider.
//    //                IOpcProvider? newProvider;

//    //                lock (_sync)
//    //                {
//    //                    _providers.TryGetValue(
//    //                        server.ServerId,
//    //                        out newProvider);
//    //                }

//    //                if (newProvider?.Status == DeviceStatus.Online)
//    //                {
//    //                    _log.LogInformation(
//    //                        "Server {Server} automatically reconnected successfully " +
//    //                        "after {Attempt} attempt(s).",
//    //                        server.ServerId,
//    //                        attempt);

//    //                    return;
//    //                }

//    //                throw new InvalidOperationException(
//    //                    $"Provider for '{server.ServerId}' did not become Online.");
//    //            }
//    //            catch (OperationCanceledException)
//    //                when (ct.IsCancellationRequested)
//    //            {
//    //                break;
//    //            }
//    //            catch (Exception ex)
//    //            {
//    //                if (attempt == 1 || attempt % 10 == 0)
//    //                {
//    //                    _log.LogError(
//    //                        ex,
//    //                        "Automatic reconnect attempt {Attempt} failed for {Server}.",
//    //                        attempt,
//    //                        server.ServerId);
//    //                }
//    //                else
//    //                {
//    //                    _log.LogWarning(
//    //                        "Automatic reconnect attempt {Attempt} failed for {Server}: {Message}",
//    //                        attempt,
//    //                        server.ServerId,
//    //                        ex.Message);
//    //                }

//    //                // IMPORTANT:
//    //                // Do NOT return.
//    //                // Do NOT start another reconnect loop.
//    //                // Continue this same loop with exponential backoff.
//    //            }
//    //        }
//    //    }
//    //    catch (OperationCanceledException)
//    //    {
//    //        // Normal service shutdown.
//    //    }
//    //    finally
//    //    {
//    //        lock (_sync)
//    //        {
//    //            _reconnecting.Remove(server.ServerId);
//    //        }
//    //    }
//    //}
//    private async Task ReconnectLoopAsync(
//        OpcServerOptions server,
//        CancellationToken ct)
//    {
//        lock (_sync)
//        {
//            if (!_reconnecting.Add(server.ServerId))
//            {
//                _log.LogDebug(
//                    "Reconnect already running for {ServerId}.",
//                    server.ServerId);

//                return;
//            }
//        }

//        var attempt = 0;

//        try
//        {
//            while (!ct.IsCancellationRequested)
//            {
//                attempt++;

//                var delayMs = Math.Min(
//                    60_000,
//                    (int)(server.ReconnectDelayMs *
//                          Math.Pow(1.5, Math.Min(attempt - 1, 10))));

//                _log.LogWarning(
//                    "Automatic reconnect attempt {Attempt} for {ServerId} " +
//                    "in {DelaySeconds:F1} seconds.",
//                    attempt,
//                    server.ServerId,
//                    delayMs / 1000.0);

//                await Task.Delay(
//                    TimeSpan.FromMilliseconds(delayMs),
//                    ct);

//                if (ct.IsCancellationRequested)
//                    break;

//                IOpcProvider? oldProvider = null;

//                try
//                {
//                    // Get old failed provider.
//                    lock (_sync)
//                    {
//                        _providers.TryGetValue(
//                            server.ServerId,
//                            out oldProvider);

//                        _providers.Remove(server.ServerId);
//                    }

//                    // Completely dispose failed provider.
//                    if (oldProvider is not null)
//                    {
//                        try
//                        {
//                            await oldProvider.DisposeAsync();

//                            _log.LogInformation(
//                                "Old provider disposed for {ServerId}.",
//                                server.ServerId);
//                        }
//                        catch (Exception ex)
//                        {
//                            _log.LogWarning(
//                                ex,
//                                "Error disposing old provider for {ServerId}.",
//                                server.ServerId);
//                        }
//                    }

//                    _log.LogInformation(
//                        "Creating fresh {Protocol} provider for {ServerId}.",
//                        server.Protocol,
//                        server.ServerId);

//                    // Connect + Subscribe + Start Polling.
//                    await StartServerAsync(
//                        server,
//                        globalSim: false,
//                        ct,
//                        fromReconnect: true);

//                    IOpcProvider? newProvider = null;

//                    lock (_sync)
//                    {
//                        _providers.TryGetValue(
//                            server.ServerId,
//                            out newProvider);
//                    }

//                    if (newProvider is not null &&
//                        newProvider.Status == DeviceStatus.Online)
//                    {
//                        _log.LogInformation(
//                            "Automatic reconnect SUCCESS for {ServerId} " +
//                            "after {Attempt} attempt(s).",
//                            server.ServerId,
//                            attempt);

//                        return;
//                    }

//                    _log.LogWarning(
//                        "Reconnect attempt {Attempt} for {ServerId} " +
//                        "did not result in Online status.",
//                        attempt,
//                        server.ServerId);
//                }
//                catch (OperationCanceledException)
//                    when (ct.IsCancellationRequested)
//                {
//                    break;
//                }
//                catch (Exception ex)
//                {
//                    _log.LogWarning(
//                        ex,
//                        "Automatic reconnect attempt {Attempt} failed for {ServerId}. " +
//                        "Will retry.",
//                        attempt,
//                        server.ServerId);

//                    // IMPORTANT:
//                    // Do NOT return.
//                    // Do NOT start another reconnect loop.
//                    // This same loop will retry.
//                }
//            }
//        }
//        catch (OperationCanceledException)
//            when (ct.IsCancellationRequested)
//        {
//            // Normal service shutdown.
//        }
//        finally
//        {
//            lock (_sync)
//            {
//                _reconnecting.Remove(server.ServerId);
//            }

//            _log.LogInformation(
//                "Reconnect loop ended for {ServerId}.",
//                server.ServerId);
//        }
//    }

//    /// <summary>
//    /// ITagWriter: write a value back to a tag by TagKey ("Maximus.StartTimeActionSummary").
//    /// <summary>
//    /// ITagWriter: write a value back to a tag by TagKey ("Maximus.StartTimeActionSummary").
//    /// Resolves which server owns the tag and what its address is, from the running config.
//    /// </summary>
//    public async Task WriteAsync(string tagKey, object? value, CancellationToken ct)
//    {
//        var bare = tagKey.Contains('.') ? tagKey[(tagKey.LastIndexOf('.') + 1)..] : tagKey;

//        foreach (var (serverId, server) in _serverOptions)
//        {
//            var tag = server.Devices.SelectMany(d => d.Tags)
//                .FirstOrDefault(t => t.TagName.Equals(bare, StringComparison.OrdinalIgnoreCase));
//            if (tag is null) continue;

//            IOpcProvider? provider;
//            lock (_sync) _providers.TryGetValue(serverId, out provider);
//            if (provider is null)
//                throw new InvalidOperationException($"Server '{serverId}' is not connected; cannot write {tagKey}.");

//            await provider.WriteAsync(tag.NodeId, value, ct);
//            _log.LogInformation("Wrote {Value} to {TagKey} ({NodeId}) on {Server}", value, tagKey, tag.NodeId, serverId);
//            return;
//        }
//        throw new InvalidOperationException($"Tag '{tagKey}' is not configured on any enabled server; cannot write.");
//    }

//    /// <summary>
//    /// Connection-alarm write: targets a specific server by ServerId.
//    ///
//    /// nodeId override (optional)
//    /// ──────────────────────────
//    /// When <paramref name="nodeId"/> is supplied it is used directly as the wire address
//    /// on the target server (OPC DA ItemID or S7 DB address). This lets alarm rules write
//    /// to tags that are NOT part of the OPC polling subscription — no need to add a
//    /// monitored-tag row in the database just to have a writable alarm bit.
//    ///
//    /// When <paramref name="nodeId"/> is null the method falls back to the existing
//    /// behaviour: it looks up <paramref name="tagKey"/> by TagName in the server's
//    /// configured tag list and uses that tag's NodeId.
//    ///
//    /// Connection-state pre-check
//    /// ──────────────────────────
//    /// The provider's Status is checked before the write. If the target is not Online
//    /// an <see cref="InvalidOperationException"/> is thrown with a descriptive message.
//    /// This propagates to <c>ConnectionAlarmHostedService</c> which catches it, rate-limits
//    /// the log entry, and retries on the next evaluation cycle.
//    /// </summary>
//    public async Task WriteAsync(
//        string targetServerId,
//        string tagKey,
//        string? nodeId,
//        object? value,
//        CancellationToken ct)
//    {
//        if (!TryGetServer(targetServerId, out var actualServerId, out var server) || server is null)
//            throw new InvalidOperationException($"Server '{targetServerId}' is not configured.");

//        // Resolve the wire address: explicit override takes priority over tag-config lookup.
//        string wireAddress;
//        if (!string.IsNullOrWhiteSpace(nodeId))
//        {
//            wireAddress = nodeId;
//        }
//        else
//        {
//            var tag = server.Devices
//                .SelectMany(d => d.Tags)
//                .FirstOrDefault(t => t.TagName.Equals(tagKey, StringComparison.OrdinalIgnoreCase));

//            if (tag is null)
//                throw new InvalidOperationException(
//                    $"Tag '{tagKey}' is not configured on server '{actualServerId}'. " +
//                    "Either add a tag row in the database or supply TargetNodeId in the alarm rule.");

//            wireAddress = tag.NodeId;
//        }

//        IOpcProvider? provider;
//        lock (_sync) _providers.TryGetValue(actualServerId, out provider);

//        if (provider is null)
//            throw new InvalidOperationException($"Server '{actualServerId}' provider is null (not yet initialised).");

//        // Pre-check: don't attempt COM/TCP write to an offline provider.
//        if (provider.Status != DeviceStatus.Online)
//            throw new InvalidOperationException(
//                $"Server '{actualServerId}' is {provider.Status}; write of '{tagKey}' skipped.");

//        await provider.WriteAsync(wireAddress, value, ct);

//        _log.LogInformation(
//            "Connection alarm write: {ServerId}.{TagName} ({NodeId}) = {Value}",
//            actualServerId, tagKey, wireAddress, value);
//    }

//    private static string NormalizeServerId(string value) =>
//        value.Trim().Replace("_", "-", StringComparison.OrdinalIgnoreCase);

//    private bool TryGetServer(
//        string requestedServerId,
//        out string actualServerId,
//        out OpcServerOptions? server)
//    {
//        var normalized = NormalizeServerId(requestedServerId);

//        lock (_sync)
//        {
//            foreach (var pair in _serverOptions)
//            {
//                if (NormalizeServerId(pair.Key).Equals(normalized, StringComparison.OrdinalIgnoreCase))
//                {
//                    actualServerId = pair.Key;
//                    server = pair.Value;
//                    return true;
//                }
//            }
//        }

//        actualServerId = requestedServerId;
//        server = null;
//        return false;
//    }

//    public async Task StopAllAsync()
//    {
//        List<IOpcProvider> providers;
//        lock (_sync) { providers = _providers.Values.ToList(); _providers.Clear(); }
//        foreach (var p in providers) { try { await p.DisposeAsync(); } catch { /* best effort */ } }
//    }

//    public async ValueTask DisposeAsync() => await StopAllAsync();
//}
using System.Collections.Concurrent;
using Maximus.Application.Pipeline;
using Maximus.Application.Resolvers;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc;

public sealed class OpcConnectionManager
    : IAsyncDisposable, ITagWriter
{
    private readonly IOpcProviderFactory _factory;
    private readonly IBackgroundTaskQueue _queue;
    private readonly IMetrics _metrics;
    private readonly DeadbandFilter _deadband;
    private readonly ILogger<OpcConnectionManager> _log;
    private readonly IIndustrialWriteAuthorizationService? _writeAuthz;
    private readonly TimeSpan _startupConnectTimeout;
    private readonly int _maxStartupConcurrency;
    private volatile bool _stopping;

    private readonly Dictionary<string, IOpcProvider> _providers =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, OpcServerOptions> _serverOptions =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, DateTimeOffset> _lastSeen =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, DeviceStatus> _deviceStatus =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, TagReading> _latestValues =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _reconnecting =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly object _sync = new();

    private DateTimeOffset _lastQueueWarn =
        DateTimeOffset.MinValue;

    private long _droppedReadings;

    public OpcConnectionManager(
        IOpcProviderFactory factory,
        IBackgroundTaskQueue queue,
        IMetrics metrics,
        DeadbandFilter deadband,
        ILogger<OpcConnectionManager> log,
        IIndustrialWriteAuthorizationService? writeAuthz = null,
        TimeSpan? startupConnectTimeout = null,
        int maxStartupConcurrency = 8)
    {
        _factory = factory;
        _queue = queue;
        _metrics = metrics;
        _deadband = deadband;
        _log = log;
        _writeAuthz = writeAuthz;
        _startupConnectTimeout = startupConnectTimeout ?? TimeSpan.FromSeconds(5);
        _maxStartupConcurrency = Math.Clamp(maxStartupConcurrency, 1, 64);
    }

    public IReadOnlyDictionary<string, DateTimeOffset> LastSeen
    {
        get
        {
            lock (_sync)
            {
                return new Dictionary<string, DateTimeOffset>(
                    _lastSeen,
                    StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    public IReadOnlyDictionary<string, DeviceStatus> DeviceStatuses
    {
        get
        {
            lock (_sync)
            {
                return new Dictionary<string, DeviceStatus>(
                    _deviceStatus,
                    StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    public long DroppedReadings =>
        Interlocked.Read(
            ref _droppedReadings);

    // ============================================================
    // START
    // ============================================================

    public async Task StartAsync(
        CcsOptions options,
        CancellationToken ct)
    {
        await StopAllAsync();
        _stopping = false;

        var enabledServers = options.OpcServers.Where(s => s.Enabled).ToList();

        lock (_sync)
        {
            _serverOptions.Clear();
            foreach (var server in enabledServers)
            {
                _serverOptions[server.ServerId] = server;
            }
        }

        if (enabledServers.Count == 0)
            return;

        // Keep legacy COM OPC DA initialization serialized for STA thread safety while
        // connecting all network/simulation servers concurrently with bounded parallelism.
        var daServers = enabledServers.Where(s => s.Protocol == OpcProtocol.Da).ToList();
        var concurrentServers = enabledServers.Where(s => s.Protocol != OpcProtocol.Da).ToList();

        var startupTasks = new List<Task>(2);

        if (daServers.Count > 0)
        {
            startupTasks.Add(Task.Run(async () =>
            {
                foreach (var server in daServers)
                {
                    ct.ThrowIfCancellationRequested();
                    await StartServerAsync(server, options.Service.SimulationMode, ct, fromReconnect: false);
                }
            }, ct));
        }

        if (concurrentServers.Count > 0)
        {
            startupTasks.Add(RunConcurrentStartupAsync(concurrentServers, options.Service.SimulationMode, ct));
        }

        await Task.WhenAll(startupTasks);
    }

    private async Task StopServerAsync(string serverId)
    {
        IOpcProvider? provider = null;
        lock (_sync)
        {
            _serverOptions.Remove(serverId);
            if (_providers.TryGetValue(serverId, out provider))
            {
                _providers.Remove(serverId);
            }
            _reconnecting.Remove(serverId);
            _deviceStatus[serverId] = DeviceStatus.Offline;
        }

        if (provider != null)
        {
            await SafeDisposeProviderAsync(provider, serverId);
        }
    }

    private static string ComputeServerFingerprint(OpcServerOptions s)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(s.ServerId).Append('|')
          .Append(s.Protocol).Append('|')
          .Append(s.EndpointUrl).Append('|')
          .Append(s.UseSecurity).Append('|')
          .Append(s.Username).Append('|')
          .Append(s.PollIntervalMs).Append('|')
          .Append(s.ReconnectDelayMs).Append(';');

        foreach (var d in s.Devices.OrderBy(x => x.DeviceId, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append(d.DeviceId).Append(':');
            foreach (var t in d.Tags.OrderBy(x => x.TagName, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(t.TagName).Append('|')
                  .Append(t.NodeId).Append('|')
                  .Append(t.DataType).Append('|')
                  .Append(t.Mode).Append('|')
                  .Append(t.SamplingIntervalMs).Append('|')
                  .Append(t.Deadband).Append(';');
            }
        }

        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>
    /// Zero-downtime differential reload: keeps unchanged servers connected without dropping
    /// active subscriptions, stops removed/disabled servers, and starts only added or modified servers.
    /// </summary>
    public async Task ApplyOptionsDiffAsync(
        CcsOptions options,
        CancellationToken ct)
    {
        _stopping = false;
        var desired = options.OpcServers.Where(s => s.Enabled).ToList();
        var desiredById = desired.ToDictionary(s => s.ServerId, StringComparer.OrdinalIgnoreCase);

        List<string> toStopIds;
        List<OpcServerOptions> toStart = new();

        lock (_sync)
        {
            toStopIds = _serverOptions.Keys
                .Where(id => !desiredById.ContainsKey(id))
                .ToList();

            foreach (var server in desired)
            {
                if (_serverOptions.TryGetValue(server.ServerId, out var existing))
                {
                    if (string.Equals(
                            ComputeServerFingerprint(existing),
                            ComputeServerFingerprint(server),
                            StringComparison.Ordinal))
                    {
                        continue; // Unchanged — keep live connection running!
                    }

                    toStopIds.Add(server.ServerId);
                }

                toStart.Add(server);
            }
        }

        if (toStopIds.Count == 0 && toStart.Count == 0)
        {
            _log.LogInformation("Diff reload: all {Count} server(s) unchanged; connections kept active.", desired.Count);
            return;
        }

        foreach (var stopId in toStopIds.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await StopServerAsync(stopId);
        }

        lock (_sync)
        {
            foreach (var server in toStart)
            {
                _serverOptions[server.ServerId] = server;
            }
        }

        var daServers = toStart.Where(s => s.Protocol == OpcProtocol.Da).ToList();
        var concurrentServers = toStart.Where(s => s.Protocol != OpcProtocol.Da).ToList();
        var tasks = new List<Task>(2);

        if (daServers.Count > 0)
        {
            tasks.Add(Task.Run(async () =>
            {
                foreach (var server in daServers)
                {
                    ct.ThrowIfCancellationRequested();
                    await StartServerAsync(server, options.Service.SimulationMode, ct, fromReconnect: false);
                }
            }, ct));
        }

        if (concurrentServers.Count > 0)
        {
            tasks.Add(RunConcurrentStartupAsync(concurrentServers, options.Service.SimulationMode, ct));
        }

        await Task.WhenAll(tasks);

        _log.LogInformation(
            "Zero-downtime diff reload complete: stopped={Stopped}, started/updated={Started}, untouched={Untouched}.",
            toStopIds.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            toStart.Count,
            Math.Max(0, desired.Count - toStart.Count));
    }

    private async Task RunConcurrentStartupAsync(
        IReadOnlyList<OpcServerOptions> servers,
        bool globalSim,
        CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(_maxStartupConcurrency, _maxStartupConcurrency);
        var tasks = servers.Select(async server =>
        {
            await gate.WaitAsync(ct);
            try
            {
                await StartServerAsync(server, globalSim, ct, fromReconnect: false);
            }
            finally
            {
                gate.Release();
            }
        }).ToArray();

        await Task.WhenAll(tasks);
    }

    // ============================================================
    // START ONE SERVER
    // ============================================================

    private async Task StartServerAsync(
        OpcServerOptions server,
        bool globalSim,
        CancellationToken ct,
        bool fromReconnect)
    {
        ct.ThrowIfCancellationRequested();

        var descriptor =
            new OpcServerDescriptor(
                server.ServerId,
                server.Protocol,
                server.EndpointUrl,
                server.Username,
                server.Password,
                server.UseSecurity,
                server.ReconnectDelayMs,
                server.PollIntervalMs);

        var provider =
            _factory.Create(descriptor);

        provider.ValueChanged +=
            (_, reading) =>
                OnValue(
                    server,
                    reading,
                    ct);

        provider.StatusChanged +=
            (_, status) =>
                OnStatus(
                    server.ServerId,
                    status,
                    ct);

        var tags =
            MonitoredTagResolver.Resolve(server);

        try
        {
            // Connect first (initial boot enforces bounded per-server connect timeout so
            // unreachable PLCs fall into independent background reconnect without stalling peers).
            if (!fromReconnect && _startupConnectTimeout > TimeSpan.Zero && _startupConnectTimeout != Timeout.InfiniteTimeSpan)
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(_startupConnectTimeout);
                await provider.ConnectAsync(timeoutCts.Token).WaitAsync(timeoutCts.Token);
            }
            else
            {
                await provider.ConnectAsync(ct);
            }

            // Register only after successful connection.
            // This avoids exposing a half-created provider.
            lock (_sync)
            {
                _providers[server.ServerId] =
                    provider;

                _deviceStatus[server.ServerId] =
                    provider.Status;
            }

            var subscriptionTags =
                tags.Where(
                        t => t.Mode ==
                             AcquisitionMode.Subscription)
                    .ToList();

            if (subscriptionTags.Count > 0)
            {
                await provider.SubscribeAsync(
                    subscriptionTags,
                    ct);
            }

            var pollTags =
                tags.Where(
                        t => t.Mode ==
                             AcquisitionMode.Polling)
                    .ToList();

            if (pollTags.Count > 0)
            {
                _ = PollLoopAsync(
                        server,
                        provider,
                        pollTags,
                        ct)
                    .ContinueWith(
                        task =>
                        {
                            if (task.Exception is not null)
                            {
                                _log.LogError(
                                    task.Exception,
                                    "Poll loop terminated for {Server}.",
                                    server.ServerId);
                            }
                        },
                        TaskContinuationOptions.OnlyOnFaulted);
            }

            _log.LogInformation(
                "{Protocol} server {ServerId} is ONLINE.",
                server.Protocol,
                server.ServerId);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            await SafeDisposeProviderAsync(
                provider,
                server.ServerId);

            throw;
        }
        catch (Exception ex)
        {
            await SafeDisposeProviderAsync(
                provider,
                server.ServerId);

            if (!fromReconnect && !_stopping)
            {
                lock (_sync)
                {
                    _deviceStatus[server.ServerId] = DeviceStatus.Faulted;
                }
            }

            _log.LogError(
                ex,
                "Server {ServerId} failed to start.",
                server.ServerId);

            if (fromReconnect)
            {
                // ReconnectLoop owns retry.
                throw;
            }

            _log.LogWarning(
                "Initial connection failed for {ServerId}. " +
                "Automatic reconnect scheduled.",
                server.ServerId);

            StartReconnectLoop(
                server,
                ct);
        }
    }

    // ============================================================
    // VALUE
    // ============================================================

    private void OnValue(
        OpcServerOptions server,
        TagReading reading,
        CancellationToken ct)
    {
        _latestValues[reading.TagName] =
            reading;

        if (reading.Quality != Quality.Good)
        {
            _log.LogWarning(
                "READ OPC BAD: Tag={Tag}, Quality={Quality}, Status={Status}",
                reading.TagName,
                reading.Quality,
                reading.Status);
        }

        lock (_sync)
        {
            _lastSeen[reading.DeviceId] =
                DateTimeOffset.UtcNow;
        }

        _metrics.IncReadings(1);

        var deadband =
            server.Devices
                .SelectMany(d => d.Tags)
                .FirstOrDefault(
                    t => t.TagName.Equals(
                        reading.TagName,
                        StringComparison.OrdinalIgnoreCase))
                ?.Deadband ?? 0;

        if (!_deadband.ShouldForward(
                reading,
                deadband))
        {
            return;
        }

        Enqueue(
            reading,
            ct);

        _metrics.RecordQueueDepth(
            _queue.Count);
    }

    // ============================================================
    // LATEST VALUE
    // ============================================================

    public IReadOnlyList<TagReading> GetLatestValuesSnapshot()
    {
        return _latestValues.Values
            .OrderBy(r => r.ServerId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.TagName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool TryGetLatestValue(
        string tagKey,
        out TagReading reading)
    {
        if (_latestValues.TryGetValue(
                tagKey,
                out reading))
        {
            return true;
        }

        foreach (var pair in _latestValues)
        {
            var key = pair.Key;

            var bare =
                key.Contains('.')
                    ? key[(key.LastIndexOf('.') + 1)..]
                    : key;

            if (bare.Equals(
                    tagKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                reading = pair.Value;
                return true;
            }
        }

        reading = default!;
        return false;
    }

    // ============================================================
    // QUEUE
    // ============================================================

    private void Enqueue(
        TagReading reading,
        CancellationToken ct)
    {
        if (_queue.TryEnqueue(reading))
            return;

        try
        {
            var wrote =
                _queue.EnqueueAsync(
                        reading,
                        ct)
                    .AsTask()
                    .Wait(
                        5000,
                        ct);

            if (wrote)
                return;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _log.LogError(
                ex,
                "Enqueue failed for {Tag}.",
                reading.TagName);
        }

        Interlocked.Increment(
            ref _droppedReadings);

        var now =
            DateTimeOffset.UtcNow;

        if (now - _lastQueueWarn >
            TimeSpan.FromSeconds(30))
        {
            _lastQueueWarn = now;

            _log.LogError(
                "Acquisition queue saturated. " +
                "Reading DROPPED. Tag={Tag}, Depth={Depth}, Dropped={Dropped}",
                reading.TagName,
                _queue.Count,
                Interlocked.Read(
                    ref _droppedReadings));
        }
    }

    // ============================================================
    // STATUS
    // ============================================================

    private void OnStatus(
        string serverId,
        DeviceStatus status,
        CancellationToken ct)
    {
        lock (_sync)
        {
            _deviceStatus[serverId] =
                status;
        }

        _metrics.SetDeviceStatus(
            serverId,
            status);

        if (_stopping || ct.IsCancellationRequested)
            return;

        if (status is DeviceStatus.Faulted
            or DeviceStatus.Offline)
        {
            if (TryGetServer(
                    serverId,
                    out _,
                    out var server) &&
                server is not null)
            {
                _log.LogWarning(
                    "COMMUNICATION LOST: Server={ServerId}, Status={Status}. " +
                    "Automatic reconnect starting.",
                    serverId,
                    status);

                StartReconnectLoop(
                    server,
                    ct);
            }
        }
    }

    // ============================================================
    // START RECONNECT ONLY ONCE
    // ============================================================

    private void StartReconnectLoop(
        OpcServerOptions server,
        CancellationToken ct)
    {
        if (_stopping || ct.IsCancellationRequested)
            return;

        lock (_sync)
        {
            if (!_reconnecting.Add(
                    server.ServerId))
            {
                return;
            }
        }

        _ = ReconnectLoopAsync(
            server,
            ct);
    }

    // ============================================================
    // POLL LOOP
    // ============================================================

    private async Task PollLoopAsync(
        OpcServerOptions server,
        IOpcProvider provider,
        IReadOnlyList<MonitoredTag> tags,
        CancellationToken ct)
    {
        while (!ct.IsCancellationRequested &&
               ReferenceEquals(
                   GetProvider(server.ServerId),
                   provider) &&
               provider.Status ==
               DeviceStatus.Online)
        {
            try
            {
                var readings =
                    await provider.ReadAsync(
                        tags,
                        ct);

                foreach (var reading in readings)
                {
                    OnValue(
                        server,
                        reading,
                        ct);
                }
            }
            catch (OperationCanceledException)
                when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    ex,
                    "Poll error on {ServerId}.",
                    server.ServerId);
            }

            try
            {
                await Task.Delay(
                    Math.Max(
                        100,
                        server.PollIntervalMs),
                    ct);
            }
            catch (OperationCanceledException)
                when (ct.IsCancellationRequested)
            {
                break;
            }
        }

        _log.LogDebug(
            "Poll loop ended for {ServerId}. Status={Status}",
            server.ServerId,
            provider.Status);
    }

    // ============================================================
    // AUTOMATIC RECONNECT
    // ============================================================

    private async Task ReconnectLoopAsync(
        OpcServerOptions server,
        CancellationToken ct)
    {
        var attempt = 0;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                attempt++;

                var baseDelay =
                    Math.Max(
                        250,
                        server.ReconnectDelayMs);

                var delayMs =
                    Math.Min(
                        60_000,
                        (int)(
                            baseDelay *
                            Math.Pow(
                                1.5,
                                Math.Min(
                                    attempt - 1,
                                    10))));

                _log.LogWarning(
                    "Automatic reconnect attempt {Attempt} for {ServerId} " +
                    "in {Delay:F1}s.",
                    attempt,
                    server.ServerId,
                    delayMs / 1000.0);

                await Task.Delay(
                    delayMs,
                    ct);

                if (ct.IsCancellationRequested)
                    break;

                IOpcProvider? oldProvider;

                lock (_sync)
                {
                    _providers.TryGetValue(
                        server.ServerId,
                        out oldProvider);

                    _providers.Remove(
                        server.ServerId);

                    _deviceStatus[
                        server.ServerId] =
                        DeviceStatus.Connecting;
                }

                // IMPORTANT:
                // Dispose the failed S7/DA provider before creating
                // another one.
                if (oldProvider is not null)
                {
                    await SafeDisposeProviderAsync(
                        oldProvider,
                        server.ServerId);
                }

                try
                {
                    _log.LogInformation(
                        "Creating fresh {Protocol} provider for {ServerId}.",
                        server.Protocol,
                        server.ServerId);

                    await StartServerAsync(
                        server,
                        globalSim: false,
                        ct,
                        fromReconnect: true);

                    IOpcProvider? newProvider;

                    lock (_sync)
                    {
                        _providers.TryGetValue(
                            server.ServerId,
                            out newProvider);
                    }

                    if (newProvider is not null &&
                        newProvider.Status ==
                        DeviceStatus.Online)
                    {
                        lock (_sync)
                        {
                            _deviceStatus[
                                server.ServerId] =
                                DeviceStatus.Online;
                        }

                        _log.LogInformation(
                            "==================================================");
                        _log.LogInformation(
                            "AUTOMATIC RECONNECT SUCCESS");
                        _log.LogInformation(
                            "Server={ServerId}");
                        _log.LogInformation(
                            "Protocol={Protocol}",
                            server.Protocol);
                        _log.LogInformation(
                            "Attempt={Attempt}",
                            attempt);
                        _log.LogInformation(
                            "==================================================");

                        return;
                    }

                    throw new InvalidOperationException(
                        $"New provider for '{server.ServerId}' " +
                        "did not become Online.");
                }
                catch (OperationCanceledException)
                    when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    lock (_sync)
                    {
                        _deviceStatus[
                            server.ServerId] =
                            DeviceStatus.Faulted;
                    }

                    _metrics.SetDeviceStatus(
                        server.ServerId,
                        DeviceStatus.Faulted);

                    _log.LogWarning(
                        ex,
                        "Automatic reconnect attempt {Attempt} failed for {ServerId}. " +
                        "Will retry.",
                        attempt,
                        server.ServerId);

                    // Continue SAME loop.
                }
            }
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            lock (_sync)
            {
                _reconnecting.Remove(
                    server.ServerId);
            }

            _log.LogInformation(
                "Reconnect loop ended for {ServerId}.",
                server.ServerId);
        }
    }

    // ============================================================
    // GET CURRENT PROVIDER
    // ============================================================

    private IOpcProvider? GetProvider(
        string serverId)
    {
        lock (_sync)
        {
            _providers.TryGetValue(
                serverId,
                out var provider);

            return provider;
        }
    }

    // ============================================================
    // WRITE
    // ============================================================

    public Task WriteAsync(
        string tagKey,
        object? value,
        CancellationToken ct)
        => WriteAuthorizedAsync(
            SecurityPrincipal.CreateSystemService("Maximus.DataService.PostAction", null, CcsPermissions.TagsWrite, CcsPermissions.PlcWrite),
            tagKey, value, ct, reason: "Internal post-action handshake");

    public async Task WriteAuthorizedAsync(
        SecurityPrincipal principal,
        string tagKey,
        object? value,
        CancellationToken ct,
        string? secondaryApprover = null,
        string? reason = null)
    {
        var bare =
            tagKey.Contains('.')
                ? tagKey[(tagKey.LastIndexOf('.') + 1)..]
                : tagKey;

        foreach (var pair in _serverOptions)
        {
            var serverId =
                pair.Key;

            var server =
                pair.Value;

            var tag =
                server.Devices
                    .SelectMany(d => d.Tags)
                    .FirstOrDefault(
                        t => t.TagName.Equals(
                            bare,
                            StringComparison.OrdinalIgnoreCase));

            if (tag is null)
                continue;

            IOpcProvider? provider;

            lock (_sync)
            {
                _providers.TryGetValue(
                    serverId,
                    out provider);
            }

            if (provider is null)
            {
                throw new InvalidOperationException(
                    $"Server '{serverId}' provider is not connected.");
            }

            if (provider.Status !=
                DeviceStatus.Online)
            {
                throw new InvalidOperationException(
                    $"Server '{serverId}' is {provider.Status}.");
            }

            if (_writeAuthz is not null)
            {
                var devId = server.Devices.FirstOrDefault(d => d.Tags.Contains(tag))?.DeviceId ?? serverId;
                var authRes = await _writeAuthz.AuthorizeWriteAsync(new IndustrialWriteRequest(
                    principal, serverId, devId, tag.TagName, tag.NodeId, value, tag.DataType,
                    provider.Status, provider.Protocol == OpcProtocol.Simulation,
                    SecondaryApproverUserName: secondaryApprover, Reason: reason), ct).ConfigureAwait(false);
                if (!authRes.Allowed)
                    throw new UnauthorizedAccessException(authRes.Reason);
            }

            await provider.WriteAsync(
                tag.NodeId,
                value,
                ct);

            _log.LogInformation(
                "Wrote {Value} to {TagKey} ({NodeId}) on {Server}",
                value,
                tagKey,
                tag.NodeId,
                serverId);

            return;
        }

        throw new InvalidOperationException(
            $"Tag '{tagKey}' is not configured.");
    }

    // ============================================================
    // CONNECTION ALARM WRITE
    // ============================================================

    public async Task WriteAsync(
        string targetServerId,
        string tagKey,
        string? nodeId,
        object? value,
        CancellationToken ct)
    {
        if (!TryGetServer(
                targetServerId,
                out var actualServerId,
                out var server) ||
            server is null)
        {
            throw new InvalidOperationException(
                $"Server '{targetServerId}' is not configured.");
        }

        string wireAddress;

        if (!string.IsNullOrWhiteSpace(nodeId))
        {
            wireAddress = nodeId;
        }
        else
        {
            var tag =
                server.Devices
                    .SelectMany(d => d.Tags)
                    .FirstOrDefault(
                        t => t.TagName.Equals(
                            tagKey,
                            StringComparison.OrdinalIgnoreCase));

            if (tag is null)
            {
                throw new InvalidOperationException(
                    $"Tag '{tagKey}' is not configured on " +
                    $"server '{actualServerId}'.");
            }

            wireAddress = tag.NodeId;
        }

        IOpcProvider? provider;

        lock (_sync)
        {
            _providers.TryGetValue(
                actualServerId,
                out provider);
        }

        if (provider is null)
        {
            throw new InvalidOperationException(
                $"Server '{actualServerId}' provider is null.");
        }

        if (provider.Status !=
            DeviceStatus.Online)
        {
            throw new InvalidOperationException(
                $"Server '{actualServerId}' is {provider.Status}; " +
                $"write skipped.");
        }

        if (_writeAuthz is not null)
        {
            var sysPrincipal = SecurityPrincipal.CreateSystemService(
                "Maximus.DataService.ConnectionAlarm", null, CcsPermissions.TagsWrite, CcsPermissions.PlcWrite);
            var authRes = await _writeAuthz.AuthorizeWriteAsync(new IndustrialWriteRequest(
                sysPrincipal, actualServerId, actualServerId, tagKey, wireAddress, value, TagDataType.Bool,
                provider.Status, provider.Protocol == OpcProtocol.Simulation,
                Reason: "Connection alarm health sync"), ct).ConfigureAwait(false);
            if (!authRes.Allowed)
                throw new UnauthorizedAccessException(authRes.Reason);
        }

        await provider.WriteAsync(
            wireAddress,
            value,
            ct);

        _log.LogInformation(
            "Connection alarm write: {ServerId}.{TagName} ({NodeId}) = {Value}",
            actualServerId,
            tagKey,
            wireAddress,
            value);
    }

    // ============================================================
    // SERVER LOOKUP
    // ============================================================

    private static string NormalizeServerId(
        string value)
    {
        return value
            .Trim()
            .Replace(
                "_",
                "-",
                StringComparison.OrdinalIgnoreCase);
    }

    private bool TryGetServer(
        string requestedServerId,
        out string actualServerId,
        out OpcServerOptions? server)
    {
        var normalized =
            NormalizeServerId(
                requestedServerId);

        lock (_sync)
        {
            foreach (var pair in _serverOptions)
            {
                if (NormalizeServerId(pair.Key)
                    .Equals(
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                {
                    actualServerId =
                        pair.Key;

                    server =
                        pair.Value;

                    return true;
                }
            }
        }

        actualServerId =
            requestedServerId;

        server = null;

        return false;
    }

    // ============================================================
    // SAFE PROVIDER DISPOSE
    // ============================================================

    private async Task SafeDisposeProviderAsync(
        IOpcProvider provider,
        string serverId)
    {
        try
        {
            await provider.DisposeAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(
                ex,
                "Error disposing provider for {ServerId}.",
                serverId);
        }
    }

    // ============================================================
    // STOP ALL
    // ============================================================

    public async Task StopAllAsync()
    {
        _stopping = true;
        List<IOpcProvider> providers;

        lock (_sync)
        {
            providers =
                _providers.Values.ToList();

            _providers.Clear();

            foreach (var serverId in
                     _deviceStatus.Keys.ToList())
            {
                _deviceStatus[serverId] =
                    DeviceStatus.Offline;
            }
        }

        foreach (var provider in providers)
        {
            await SafeDisposeProviderAsync(
                provider,
                provider.ServerId);
        }

        lock (_sync)
        {
            _reconnecting.Clear();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAllAsync();
    }
}