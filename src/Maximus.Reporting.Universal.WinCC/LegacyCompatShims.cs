using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Maximus.Reporting.Universal.WinCC
{
    /// <summary>
    /// Backward-compatibility COM shim matching legacy <c>Maximus.Reporting.WinCC.CcsReportControl</c>
    /// GUID so existing deployed WinCC <c>.pdl</c> pictures route straight to <see cref="MaximusReportControl"/>.
    /// </summary>
    [ComVisible(true)]
    [Guid("4C53524E-0002-0002-0001-436353526570")]
    [ProgId("Maximus.Reporting.WinCC.CcsReportControl")]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    [ToolboxItem(false)]
    public sealed class LegacyCcsReportControlShim : MaximusReportControl
    {
    }

    /// <summary>
    /// Backward-compatibility COM shim matching legacy <c>Maximus.Reporting.BlenderWinCC</c>
    /// GUID so existing deployed Blender WinCC <c>.pdl</c> pictures route straight to <see cref="MaximusReportControl"/>.
    /// </summary>
    [ComVisible(true)]
    [Guid("B2C3D4E5-0002-0002-0001-426C656E6465")]
    [ProgId("Maximus.Reporting.BlenderWinCC.CcsReportControl")]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    [ToolboxItem(false)]
    public sealed class LegacyBlenderReportControlShim : MaximusReportControl
    {
    }
}
