using System.Diagnostics.Metrics;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Metrics;

/// <summary>
/// Metrics facade over System.Diagnostics.Metrics (OpenTelemetry/Prometheus friendly).
/// Counters and gauges are exported by the Worker's OpenTelemetry Prometheus endpoint.
/// </summary>
public sealed class CcsMetrics : IMetrics
{
    public const string MeterName = "Maximus.DataService";
    private readonly Counter<long> _readings, _persisted, _storeForward, _deadLetter;
    private readonly Histogram<double> _batchLatency;
    private volatile int _queueDepth;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DeviceStatus> _status = new();

    public CcsMetrics(IMeterFactory factory)
    {
        var m = factory.Create(MeterName);
        _readings     = m.CreateCounter<long>("ccs.readings.total", "readings", "OPC readings ingested");
        _persisted    = m.CreateCounter<long>("ccs.persisted.total", "rows", "Readings persisted to history");
        _storeForward = m.CreateCounter<long>("ccs.storeforward.total", "rows", "Readings buffered to store-and-forward");
        _deadLetter   = m.CreateCounter<long>("ccs.deadletter.total", "batches", "Batches dead-lettered");
        _batchLatency = m.CreateHistogram<double>("ccs.batch.latency", "ms", "Batch persistence latency");
        m.CreateObservableGauge("ccs.queue.depth", () => _queueDepth, "items", "Background queue depth");
        m.CreateObservableGauge("ccs.devices.online",
            () => _status.Count(kv => kv.Value == DeviceStatus.Online), "devices", "Online devices");
    }

    public void IncReadings(long n) => _readings.Add(n);
    public void IncPersisted(long n) => _persisted.Add(n);
    public void IncStoreForward(long n) => _storeForward.Add(n);
    public void IncDeadLetter(long n) => _deadLetter.Add(n);
    public void RecordQueueDepth(int depth) => _queueDepth = depth;
    public void RecordBatchLatency(double ms) => _batchLatency.Record(ms);
    public void SetDeviceStatus(string deviceId, DeviceStatus status) => _status[deviceId] = status;
    public IReadOnlyDictionary<string, DeviceStatus> DeviceStatuses => _status;
}
