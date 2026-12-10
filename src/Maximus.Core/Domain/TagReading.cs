using Maximus.Core.Enums;

namespace Maximus.Core.Domain;

/// <summary>
/// Immutable unit of acquired data flowing through the pipeline: OPC provider ->
/// background queue -> batch writer -> TagHistory. Carries both source and server
/// timestamps for 21 CFR Part 11 "contemporaneous" traceability.
/// </summary>
public sealed record TagReading
{
    public required string Machine { get; init; }          // logical machine / device
    public required string ServerId { get; init; }         // originating OPC server id
    public required string DeviceId { get; init; }         // originating device id
    public required string TagName { get; init; }           // fully-qualified tag / node id
    public required object? Value { get; init; }            // raw value
    public required Quality Quality { get; init; }          // mapped quality
    public required DateTimeOffset SourceTimestamp { get; init; } // from the device/OPC item
    public DateTimeOffset ServerTimestamp { get; init; } = DateTimeOffset.UtcNow; // ingest time
    public string Status { get; init; } = "OK";            // provider status text
    public TagDataType DataType { get; init; } = TagDataType.Double;

    public double? AsDouble() =>
        Value is null ? null :
        double.TryParse(Convert.ToString(Value, System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;
}
