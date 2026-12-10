namespace Maximus.Infrastructure.Opc.Browsing;

public record OpcBrowseNode(
    string Id,
    string Name,
    string DisplayName,
    string NodeClass, // "Folder", "Object", "Variable", "Branch", "Leaf", "Method"
    string? DataType,
    string? Quality,
    object? Value,
    bool HasChildren,
    string? ParentId = null,
    int Level = 0,
    int ChildrenCount = 0,
    string? Description = null,
    string? Unit = null
);

public record OpcServerOption(
    string ServerId,
    string Name,
    string Protocol, // "OpcUa", "OpcDa", "Simulation"
    string EndpointUrl,
    string Vendor,
    bool IsAvailable
);
