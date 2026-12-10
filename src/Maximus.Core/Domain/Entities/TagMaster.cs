namespace Maximus.Core.Domain.Entities;

/// <summary>TagMaster table entity.</summary>
public class TagMaster : EntityBase
{
    /// <summary>business key, unique</summary>
    public string? TagKey { get; set; } = string.Empty;
    /// <summary>FK -> DeviceMaster.DeviceKey</summary>
    public string DeviceKey { get; set; } = string.Empty;
    /// <summary>OPC UA NodeId or DA ItemId</summary>
    public string NodeId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Units { get; set; }
    public Maximus.Core.Enums.TagDataType DataType { get; set; }
    public bool Enabled { get; set; } = true;
}
