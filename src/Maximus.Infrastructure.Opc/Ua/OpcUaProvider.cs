using System.Collections.Concurrent;
using System.Security;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Maximus.Infrastructure.Opc.Providers;
using Maximus.Infrastructure.Security;
using Opc.Ua;
using Opc.Ua.Client;
using Opc.Ua.Configuration;

namespace Maximus.Infrastructure.Opc.Ua;

/// <summary>
/// Enterprise OPC UA provider built on the OPC Foundation .NET Standard stack:
/// - Primary / Backup endpoint failover (comma-separated URLs or ?backupHost=...)
/// - KeepAlive health recovery (Online / Degraded / Faulted) &amp; clean subscription replacement
/// - Per-tag deadband filtering, ReadAsync, WriteAsync, and PingAsync
/// </summary>
public sealed class OpcUaProvider : OpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.Ua;

    private readonly IReadOnlyList<string> _endpoints;
    private readonly bool _useSecurity;
    private readonly string? _user;
    private readonly string? _password;
    private readonly ILogger _log;
    private readonly ICertificateValidationService _certValidator;
    private readonly ConcurrentDictionary<string, MonitoredTag> _tagLookup = new(StringComparer.OrdinalIgnoreCase);

    private ApplicationConfiguration? _appConfig;
    private ISession? _session;
    private Subscription? _subscription;
    private int _activeIdx;
    private int _consecutiveBadKeepAlives;
    private string _activeEndpoint;

    public OpcUaProvider(string serverId, string endpointUrl, bool useSecurity,
        string? user, string? password, ILogger log, ICertificateValidationService? certValidator = null) : base(serverId)
    {
        _endpoints = ParseEndpoints(endpointUrl);
        _activeEndpoint = _endpoints[0];
        _useSecurity = useSecurity;
        _user = user;
        _password = password;
        _log = log;
        _certValidator = certValidator ?? new CertificateValidationService();
    }

    public static IReadOnlyList<string> ParseEndpoints(string endpointUrl)
    {
        if (string.IsNullOrWhiteSpace(endpointUrl))
            throw new ArgumentException("OPC UA EndpointUrl cannot be empty.", nameof(endpointUrl));

        var raw = endpointUrl.Trim();
        string? backupQueryHost = null;
        int qIdx = raw.IndexOf('?');
        if (qIdx >= 0)
        {
            var query = raw[(qIdx + 1)..];
            raw = raw[..qIdx];
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                if (kv.Length == 2 && kv[0].Trim().Equals("backupHost", StringComparison.OrdinalIgnoreCase))
                    backupQueryHost = Uri.UnescapeDataString(kv[1].Trim());
            }
        }

        var list = raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrEmpty(x))
            .ToList();

        if (!string.IsNullOrWhiteSpace(backupQueryHost))
        {
            var b = backupQueryHost.Contains("://", StringComparison.Ordinal)
                ? backupQueryHost
                : $"opc.tcp://{backupQueryHost}:4840";
            if (!list.Contains(b, StringComparer.OrdinalIgnoreCase))
                list.Add(b);
        }

        return list.Count > 0 ? list : new List<string> { endpointUrl.Trim() };
    }

    public override async Task ConnectAsync(CancellationToken ct)
    {
        SetStatus(DeviceStatus.Connecting);
        await CloseSessionAsync(CancellationToken.None).ConfigureAwait(false);

        try
        {
            _appConfig ??= await BuildAppConfigAsync().ConfigureAwait(false);
            var userIdentity = string.IsNullOrEmpty(_user)
                ? new UserIdentity(new AnonymousIdentityToken())
                : new UserIdentity(_user, _password);

            Exception? lastEx = null;
            for (int attempt = 0; attempt < _endpoints.Count; attempt++)
            {
                int idx = (_activeIdx + attempt) % _endpoints.Count;
                var candidate = _endpoints[idx];
                try
                {
                    var endpointDescription = CoreClientUtils.SelectEndpoint(_appConfig, candidate, _useSecurity);
                    if (_useSecurity && endpointDescription.SecurityMode == MessageSecurityMode.None)
                    {
                        throw new SecurityException(
                            $"Security downgrade blocked: OPC UA server '{candidate}' returned MessageSecurityMode.None while UseSecurity=true.");
                    }

                    var endpointConfig = EndpointConfiguration.Create(_appConfig);
                    var endpoint = new ConfiguredEndpoint(null, endpointDescription, endpointConfig);

                    var session = await Session.Create(_appConfig, endpoint, false,
                        $"Maximus.DataService:{ServerId}", 60000, userIdentity, null).ConfigureAwait(false);

                    session.KeepAlive += OnSessionKeepAlive;
                    _session = session;
                    _activeIdx = idx;
                    _activeEndpoint = candidate;
                    Interlocked.Exchange(ref _consecutiveBadKeepAlives, 0);
                    SetStatus(DeviceStatus.Online);
                    _log.LogInformation("OPC UA session established to {Endpoint} on {ServerId}", candidate, ServerId);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    lastEx = ex;
                    _log.LogWarning(ex, "OPC UA connect attempt failed for {Endpoint} on {ServerId}: {Message}",
                        candidate, ServerId, ex.Message);
                }
            }

            SetStatus(DeviceStatus.Faulted);
            throw new IOException($"OPC UA connect failed across {_endpoints.Count} endpoint(s): {lastEx?.Message}", lastEx);
        }
        catch (Exception)
        {
            SetStatus(DeviceStatus.Faulted);
            throw;
        }
    }

    private void OnSessionKeepAlive(ISession sender, KeepAliveEventArgs e)
    {
        if (ServiceResult.IsGood(e.Status))
        {
            Interlocked.Exchange(ref _consecutiveBadKeepAlives, 0);
            SetStatus(DeviceStatus.Online);
        }
        else
        {
            int fails = Interlocked.Increment(ref _consecutiveBadKeepAlives);
            SetStatus(fails >= 3 ? DeviceStatus.Faulted : DeviceStatus.Degraded);
            _log.LogWarning("OPC UA KeepAlive degraded on {ServerId} ({Endpoint}): {Status} (count={Count})",
                ServerId, _activeEndpoint, e.Status, fails);
        }
    }

    public override async Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        if (_session is null) throw new InvalidOperationException("Session not connected.");

        // Clean up any existing subscription before creating a new one (prevents duplicate server notifications)
        if (_subscription is not null)
        {
            try { _subscription.Delete(true); } catch { }
            try { _session.RemoveSubscription(_subscription); } catch { }
            _subscription = null;
        }

        _tagLookup.Clear();
        _subscription = new Subscription(_session.DefaultSubscription)
        {
            PublishingInterval = tags.Count > 0 ? tags.Min(t => t.PublishingIntervalMs) : 1000,
            PublishingEnabled = true
        };
        _session.AddSubscription(_subscription);
        _subscription.Create();

        foreach (var tag in tags)
        {
            _tagLookup[tag.NodeId] = tag;
            var item = new MonitoredItem(_subscription.DefaultItem)
            {
                DisplayName = tag.TagName,
                StartNodeId = new NodeId(tag.NodeId),
                AttributeId = Attributes.Value,
                SamplingInterval = tag.SamplingIntervalMs,
                QueueSize = (uint)Math.Max(1, tag.QueueSize),
                DiscardOldest = true
            };
            if (tag.Deadband > 0)
            {
                item.Filter = new DataChangeFilter
                {
                    Trigger = DataChangeTrigger.StatusValue,
                    DeadbandType = (uint)DeadbandType.Absolute,
                    DeadbandValue = tag.Deadband
                };
            }
            item.Notification += (mi, args) => OnNotification(tag, mi, args);
            _subscription.AddItem(item);
        }
        _subscription.ApplyChanges();
        _log.LogInformation("OPC UA subscription created with {Count} monitored items on {Server}", tags.Count, ServerId);
    }

    private void OnNotification(MonitoredTag tag, MonitoredItem item, MonitoredItemNotificationEventArgs args)
    {
        foreach (var value in item.DequeueValues())
        {
            Emit(new TagReading
            {
                Machine = tag.DeviceId, ServerId = ServerId, DeviceId = tag.DeviceId, TagName = tag.TagName,
                Value = value.Value,
                Quality = MapQuality(value.StatusCode),
                SourceTimestamp = value.SourceTimestamp == DateTime.MinValue
                    ? DateTimeOffset.UtcNow : new DateTimeOffset(value.SourceTimestamp, TimeSpan.Zero),
                ServerTimestamp = DateTimeOffset.UtcNow,
                Status = value.StatusCode.ToString(),
                DataType = tag.DataType
            });
        }
    }

    public override async Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        if (_session is null || !_session.Connected) return Array.Empty<TagReading>();
        var toRead = new ReadValueIdCollection(tags.Select(t => new ReadValueId
        { NodeId = new NodeId(t.NodeId), AttributeId = Attributes.Value }));

        var response = await _session.ReadAsync(null, 0, TimestampsToReturn.Both, toRead, ct).ConfigureAwait(false);
        var list = new List<TagReading>(tags.Count);
        int i = 0;
        foreach (var tag in tags)
        {
            var dv = i < response.Results.Count ? response.Results[i++] : new DataValue(StatusCodes.BadNodeIdUnknown);
            list.Add(new TagReading
            {
                Machine = tag.DeviceId, ServerId = ServerId, DeviceId = tag.DeviceId, TagName = tag.TagName,
                Value = dv.Value, Quality = MapQuality(dv.StatusCode),
                SourceTimestamp = dv.SourceTimestamp == DateTime.MinValue
                    ? DateTimeOffset.UtcNow : new DateTimeOffset(dv.SourceTimestamp, TimeSpan.Zero),
                ServerTimestamp = DateTimeOffset.UtcNow, Status = dv.StatusCode.ToString(), DataType = tag.DataType
            });
        }
        return list;
    }

    public override async Task WriteAsync(string nodeId, object? value, CancellationToken ct)
    {
        if (_session is null || !_session.Connected) throw new InvalidOperationException("UA session not connected.");
        var write = new WriteValueCollection
        {
            new WriteValue
            {
                NodeId = new NodeId(nodeId),
                AttributeId = Attributes.Value,
                Value = new DataValue(new Variant(value))
            }
        };
        var response = await _session.WriteAsync(null, write, ct).ConfigureAwait(false);
        var status = response.Results?.FirstOrDefault();
        if (!status.HasValue)
            throw new InvalidOperationException("No write status returned from OPC UA server.");

        if (StatusCode.IsBad(status.Value))
            throw new InvalidOperationException($"UA write to {nodeId} failed: {status.Value}");
    }

    public override Task<bool> PingAsync(CancellationToken ct)
        => Task.FromResult(_session is { Connected: true } && Status != DeviceStatus.Faulted);

    public override async Task DisconnectAsync(CancellationToken ct)
    {
        try { await CloseSessionAsync(ct).ConfigureAwait(false); }
        finally { SetStatus(DeviceStatus.Offline); }
    }

    private async Task CloseSessionAsync(CancellationToken ct)
    {
        try
        {
            if (_subscription is not null) { try { _subscription.Delete(true); } catch { } _subscription = null; }
            if (_session is not null)
            {
                _session.KeepAlive -= OnSessionKeepAlive;
                try { await _session.CloseAsync(ct).ConfigureAwait(false); } catch { }
                _session.Dispose();
                _session = null;
            }
        }
        catch { }
    }

    private static Quality MapQuality(StatusCode code)
        => StatusCode.IsGood(code) ? Quality.Good : StatusCode.IsUncertain(code) ? Quality.Uncertain : Quality.Bad;

    private async Task<ApplicationConfiguration> BuildAppConfigAsync()
    {
        var app = new ApplicationInstance
        {
            ApplicationName = "Maximus.DataService",
            ApplicationType = ApplicationType.Client
        };
        var config = new ApplicationConfiguration
        {
            ApplicationName = "Maximus.DataService",
            ApplicationUri = Utils.Format("urn:{0}:Maximus.DataService", System.Net.Dns.GetHostName()),
            ApplicationType = ApplicationType.Client,
            SecurityConfiguration = new SecurityConfiguration
            {
                ApplicationCertificate = new CertificateIdentifier
                { StoreType = "Directory", StorePath = "%CommonApplicationData%/CCS/pki/own", SubjectName = "CN=Maximus.DataService" },
                TrustedPeerCertificates = new CertificateTrustList { StoreType = "Directory", StorePath = "%CommonApplicationData%/CCS/pki/trusted" },
                TrustedIssuerCertificates = new CertificateTrustList { StoreType = "Directory", StorePath = "%CommonApplicationData%/CCS/pki/issuer" },
                RejectedCertificateStore = new CertificateStoreIdentifier { StoreType = "Directory", StorePath = "%CommonApplicationData%/CCS/pki/rejected" },
                AutoAcceptUntrustedCertificates = !_useSecurity,
                AddAppCertToTrustedStore = true
            },
            TransportConfigurations = new TransportConfigurationCollection(),
            TransportQuotas = new TransportQuotas { OperationTimeout = 15000 },
            ClientConfiguration = new ClientConfiguration { DefaultSessionTimeout = 60000 },
            TraceConfiguration = new TraceConfiguration()
        };
        await config.Validate(ApplicationType.Client).ConfigureAwait(false);
        config.CertificateValidator.CertificateValidation += (_, e) =>
        {
            if (!_useSecurity)
            {
                e.Accept = true;
                return;
            }
            var res = _certValidator.Validate(new CertificateCheckRequest(
                e.Certificate, null,
                e.Error?.StatusCode == StatusCodes.BadCertificateUntrusted
                    ? System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors
                    : System.Net.Security.SslPolicyErrors.None,
                RequireChainValidation: true));
            e.Accept = res.IsValid;
            if (!res.IsValid)
                _log.LogError("OPC UA certificate rejected on {ServerId}: {Reason}", ServerId, res.Reason);
            else if (res.IsExpiringSoon)
                _log.LogWarning("OPC UA certificate expiring soon on {ServerId}: {Subject} expires {NotAfter}",
                    ServerId, e.Certificate.Subject, e.Certificate.NotAfter);
        };
        app.ApplicationConfiguration = config;
        await app.CheckApplicationInstanceCertificate(false, 2400).ConfigureAwait(false);
        return config;
    }

    public override async ValueTask DisposeAsync() => await DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
}
