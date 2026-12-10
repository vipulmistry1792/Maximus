// -----------------------------------------------------------------------------
//  Polyfills.cs
//
//  Types the modern C# compiler emits references to that don't exist in
//  .NET Framework 4.8. Providing them here lets the ported source use `init;`
//  accessors, records, and range/index syntax without a NuGet dependency.
// -----------------------------------------------------------------------------

// ReSharper disable CheckNamespace
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Marker the C# 9+ compiler looks for to enable `init;` setters and
    /// positional records. .NET 5+ ships this in mscorlib; on .NET Framework
    /// we supply our own.
    /// </summary>
    internal static class IsExternalInit { }
}
