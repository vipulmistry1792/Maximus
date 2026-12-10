//namespace Maximus.Core.Abstractions;

///// <summary>
///// Writes a value back to a tag on whichever server owns it. This is what makes the WinCC
///// handshake possible: after a row is inserted, the service must reset the trigger tag to 0
///// and set the done bit, exactly as the legacy C-scripts did.
///// </summary>
//public interface ITagWriter
//{
//    /// <summary>Write by TagKey ("Maximus.StartTimeActionSummary"). Resolves the server + address.</summary>
//    Task WriteAsync(string tagKey, object? value, CancellationToken ct);
//}
using Maximus.Core.Domain;

namespace Maximus.Core.Abstractions;

/// <summary>
/// Writes a value back to a tag on whichever server owns it.
/// Also exposes the latest live OPC value for consumers like DynamicMappingSink.
/// </summary>
public interface ITagWriter
{
    /// <summary>
    /// Write by TagKey ("Maximus.StartTimeActionSummary"). Resolves the server + address.
    /// </summary>
    Task WriteAsync(string tagKey, object? value, CancellationToken ct);

    /// <summary>
    /// Gets the latest live OPC value for a tag.
    /// Returns false if the tag has not yet been received.
    /// </summary>
    bool TryGetLatestValue(string tagKey, out TagReading reading);
}