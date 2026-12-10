using Maximus.Core.Enums;

namespace Maximus.Core.Abstractions;

/// <summary>Factory pattern: builds the right IOpcProvider for a server's protocol.</summary>
public interface IOpcProviderFactory
{
    IOpcProvider Create(OpcServerDescriptor descriptor);
}

/// <summary>Everything a provider needs to connect a single server.</summary>
public sealed record OpcServerDescriptor(
    string ServerId, OpcProtocol Protocol, string? EndpointUrl,
    string? Username, string? Password, bool UseSecurity,
    int ReconnectDelayMs, int PollIntervalMs);
