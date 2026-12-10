namespace Maximus.Infrastructure.Opc.Browsing;

public interface IOpcBrowseService
{
    Task<IReadOnlyList<OpcBrowseNode>> BrowseUaAsync(
        string endpointUrl,
        string? parentNodeId = null,
        bool recursive = false,
        int maxDepth = 10,
        CancellationToken ct = default);

    Task<IReadOnlyList<OpcBrowseNode>> BrowseDaAsync(
        string progId,
        string? parentBranch = null,
        bool recursive = false,
        int maxDepth = 10,
        CancellationToken ct = default);

    Task<IReadOnlyList<OpcServerOption>> GetAvailableDaServersAsync(
        string? host = null,
        CancellationToken ct = default);
}
