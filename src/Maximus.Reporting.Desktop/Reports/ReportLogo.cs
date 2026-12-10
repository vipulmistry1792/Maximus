using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using DevExpress.Utils;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.Desktop.Configuration;

namespace Maximus.Reporting.Desktop.Reports;

/// <summary>
/// Loads and caches the site logo for every report document.
/// </summary>
internal static class ReportLogo
{
    private static readonly ConcurrentDictionary<string, byte[]?> Cache =
        new(StringComparer.OrdinalIgnoreCase);

    public static string? ResolvePath(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured)) return null;
        try
        {
            var full = Path.IsPathRooted(configured)
                ? configured
                : Path.Combine(AppContext.BaseDirectory, configured);
            return Path.GetFullPath(full);
        }
        catch { return null; }
    }

    public static string? ResolvePath(ReportingOptions opts) => ResolvePath(opts?.LogoPath);

    public static bool IsAvailable(string? path)
    {
        var resolved = ResolvePath(path);
        return resolved is not null && File.Exists(resolved);
    }

    public static bool IsAvailable(ReportingOptions opts) => IsAvailable(opts?.LogoPath);

    public static Image? Load(string? path)
    {
        var resolved = ResolvePath(path);
        if (resolved is null || !File.Exists(resolved)) return null;
        try
        {
            var key = $"{resolved}|{File.GetLastWriteTimeUtc(resolved).Ticks}";
            var bytes = Cache.GetOrAdd(key, _ =>
            {
                try { return File.ReadAllBytes(resolved); } catch { return null; }
            });
            if (bytes is null) return null;

            using var ms = new MemoryStream(bytes, writable: false);
            return Image.FromStream(ms, false, true);
        }
        catch { return null; }
    }

    public static Image? Load(ReportingOptions opts) => Load(opts?.LogoPath);

    public static XRPictureBox? PictureBox(string? path, float x, float y,
        float height, float maxWidth)
    {
        var image = Load(path);
        if (image is null) return null;

        var ratio = image.Height > 0 ? (float)image.Width / image.Height : 1f;
        return new XRPictureBox
        {
            ImageSource = new DevExpress.XtraPrinting.Drawing.ImageSource(image),
            Sizing = ImageSizeMode.ZoomImage,
            LocationF = new PointF(x, y),
            SizeF = new SizeF(Math.Min(maxWidth, height * ratio), height),
            Name = "LogoBox",
        };
    }

    public static XRPictureBox? PictureBox(ReportingOptions opts, float x, float y,
        float height, float maxWidth) => PictureBox(opts?.LogoPath, x, y, height, maxWidth);

    public static float ReservedWidth(string? path, float height, float maxWidth,
        float gap = 10f)
    {
        var image = Load(path);
        if (image is null) return 0f;
        var ratio = image.Height > 0 ? (float)image.Width / image.Height : 1f;
        return Math.Min(maxWidth, height * ratio) + gap;
    }

    public static float ReservedWidth(ReportingOptions opts, float height, float maxWidth,
        float gap = 10f) => ReservedWidth(opts?.LogoPath, height, maxWidth, gap);
}
