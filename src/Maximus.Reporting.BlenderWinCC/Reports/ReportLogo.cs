using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using DevExpress.Utils;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.BlenderWinCC.Configuration;

namespace Maximus.Reporting.BlenderWinCC.Reports
{
/// <summary>
/// Loads and caches the site logo for every report document.
///
/// <para>GDI+ keeps the source file open for the lifetime of an Image created by
/// Image.FromFile — which is what BatchReportDocument and AuditReportDocument were doing.
/// A long-running reporting session therefore held a lock on the customer's logo file:
/// ConfigUI could not overwrite it, and on a network share the handle survived until the
/// application closed. Every image here is decoded from a byte array instead, so the file
/// handle is released before the method returns.</para>
///
/// <para>Cached per (path, last-write-time): the batch report draws the logo on the cover and
/// again in the page header of every page, and keying on the timestamp means a logo replaced
/// on disk is picked up on the next report without a restart.</para>
///
/// <para>Nothing here throws. A missing or corrupt logo is not a reason to fail a GMP batch
/// record — the report prints without it, as it did before a logo was configured.</para>
/// </summary>
internal static class ReportLogo
{
    private static readonly ConcurrentDictionary<string, byte[]?> Cache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Absolute path for the configured logo path. A relative path resolves against the
    /// application folder, so a site can ship "Assets\logo.png" next to the executable and stay
    /// portable between the commissioning laptop and the validated reporting PC.
    /// </summary>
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

            // Fresh stream and Image per call: XRPictureBox takes ownership, and handing the
            // same instance to two reports would dispose it under the second one.
            using var ms = new MemoryStream(bytes, writable: false);
            return Image.FromStream(ms, false, true);
        }
        catch { return null; }
    }

    public static Image? Load(ReportingOptions opts) => Load(opts?.LogoPath);

    /// <summary>
    /// Picture box for the logo, or null when none is available so the caller can lay out the
    /// space differently. Width is derived from the image's own aspect ratio and capped, so a
    /// wide banner and a square mark both sit correctly without per-site tuning.
    /// </summary>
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

    /// <summary>
    /// Horizontal space a header should reserve for the logo, including the gap after it. Zero
    /// when no logo is available, so text starts at the margin rather than leaving an empty
    /// gutter on a site that has not configured one.
    /// </summary>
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

    /// <summary>Returns the first candidate path whose logo file exists on disk.</summary>
    public static string? ResolveFirstAvailable(params string?[] candidates)
    {
        foreach (var c in candidates)
        {
            if (!string.IsNullOrWhiteSpace(c) && IsAvailable(c))
                return c;
        }
        return null;
    }

    /// <summary>
    /// Adds left and right header logos (<c>LeftLogoPath</c>/<c>LogoPath</c> on the left,
    /// <c>RightLogoPath</c>/<c>CustomerLogoPath</c> right-aligned) onto <paramref name="band"/>.
    /// </summary>
    public static void AddLeftRightHeaderLogos(
        XRControl band,
        ReportingOptions opts,
        float usableWidth,
        float topY,
        float logoWidth,
        float logoHeight,
        out bool hasLeft,
        out bool hasRight)
    {
        hasLeft = false;
        hasRight = false;
        if (band == null || opts == null || !opts.ShowLogoInPageHeader) return;

        var leftPath = ResolveFirstAvailable(opts.LeftLogoPath, opts.LogoPath);
        if (PictureBox(leftPath, 0f, topY, logoHeight, logoWidth) is { } leftPic)
        {
            leftPic.Name = "LeftLogoBox";
            leftPic.LocationF = new PointF(0f, topY + Math.Max(0f, (logoHeight - leftPic.HeightF) / 2f));
            band.Controls.Add(leftPic);
            hasLeft = true;
        }

        var rightPath = ResolveFirstAvailable(opts.RightLogoPath, opts.CustomerLogoPath);
        if (PictureBox(rightPath, 0f, topY, logoHeight, logoWidth) is { } rightPic)
        {
            rightPic.Name = "RightLogoBox";
            rightPic.LocationF = new PointF(usableWidth - rightPic.WidthF, topY + Math.Max(0f, (logoHeight - rightPic.HeightF) / 2f));
            band.Controls.Add(rightPic);
            hasRight = true;
        }
    }
}
}
