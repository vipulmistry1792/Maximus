using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

using System.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;

namespace Maximus.Reporting.BlenderWinCC.Reports
{
/// <summary>
/// Small, reusable helpers for building XtraReport layouts in code. Keeps the report
/// classes declarative and free of repetitive control-plumbing. All measurements are
/// in report units (1/100 inch by default), matching the XtraReports coordinate model.
/// </summary>
internal static class ReportBuilderKit
{
    /// <summary>A static (unbound) label.</summary>
    public static XRLabel Label(
        string text, float x, float y, float w, float h, Font font,
        Color? fore = null, Color? back = null,
        TextAlignmentEx align = TextAlignmentEx.TopLeft, BorderSide borders = BorderSide.None,
        bool canGrow = false)
    {
        var l = new XRLabel
        {
            Text = text,
            LocationF = new PointF(x, y),
            SizeF = new SizeF(w, h),
            Font = font,
            ForeColor = fore ?? ReportTheme.Navy,
            TextAlignment = ToAlignment(align),
            Borders = borders,
            BorderColor = ReportTheme.Line,
            CanGrow = canGrow,
            Padding = new PaddingInfo(3, 3, 1, 1),
        };
        if (back is { } b) { l.BackColor = b; }
        return l;
    }

    /// <summary>A label whose Text is bound to a data field expression, e.g. "[BatchId]".</summary>
    public static XRLabel Bound(
        string expression, float x, float y, float w, float h, Font font,
        Color? fore = null, Color? back = null,
        TextAlignmentEx align = TextAlignmentEx.TopLeft, BorderSide borders = BorderSide.None,
        bool canGrow = false)
    {
        var l = Label(string.Empty, x, y, w, h, font, fore, back, align, borders, canGrow);
        l.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expression));
        return l;
    }

    /// <summary>A horizontal rule.</summary>
    public static XRLine Rule(float x, float y, float w, Color color, float weight = 1f) => new()
    {
        LocationF = new PointF(x, y),
        SizeF = new SizeF(w, 2),
        ForeColor = color,
        LineWidth = weight,
    };

    public static DevExpress.XtraPrinting.TextAlignment ToAlignment(TextAlignmentEx a) => a switch
    {
        TextAlignmentEx.TopLeft => DevExpress.XtraPrinting.TextAlignment.TopLeft,
        TextAlignmentEx.TopCenter => DevExpress.XtraPrinting.TextAlignment.TopCenter,
        TextAlignmentEx.TopRight => DevExpress.XtraPrinting.TextAlignment.TopRight,
        TextAlignmentEx.MiddleLeft => DevExpress.XtraPrinting.TextAlignment.MiddleLeft,
        TextAlignmentEx.MiddleCenter => DevExpress.XtraPrinting.TextAlignment.MiddleCenter,
        TextAlignmentEx.MiddleRight => DevExpress.XtraPrinting.TextAlignment.MiddleRight,
        _ => DevExpress.XtraPrinting.TextAlignment.TopLeft,
    };

    /// <summary>
    /// Builds a single-row XRTable across the given width, distributing columns by the
    /// supplied relative weights. Returns the row so the caller can fill/bind the cells.
    /// </summary>
    public static (XRTable table, XRTableRow row) Row(
        float x, float y, float width, float height, float[] weights,
        Font font, Color fore, Color? back = null, BorderSide borders = BorderSide.All)
    {
        var table = new XRTable
        {
            LocationF = new PointF(x, y),
            SizeF = new SizeF(width, height),
            Font = font,
            ForeColor = fore,
            Borders = borders,
            BorderColor = ReportTheme.Line,
        };
        if (back is { } b) table.BackColor = b;

        table.BeginInit();
        var row = new XRTableRow { Font = font };
        var total = weights.Sum();
        //foreach (var wgt in weights)
        //{
        //    var cell = new XRTableCell
        //    {
        //        WidthF = width * (wgt / total),
        //        Padding = new PaddingInfo(4, 4, 2, 2),
        //        Multiline = true,
        //    };
        //    row.Cells.Add(cell);
        //}
        foreach (var wgt in weights)
        {
            var cell = new XRTableCell
            {
                Weight = wgt,
                Padding = new PaddingInfo(4, 4, 2, 2),
                Multiline = true
            };

            row.Cells.Add(cell);
        }
        table.Rows.Add(row);
        table.EndInit();
        return (table, row);
    }

    public static void SetCell(XRTableCell cell, string text, DevExpress.XtraPrinting.TextAlignment align = DevExpress.XtraPrinting.TextAlignment.MiddleLeft)
    {
        cell.Text = text;
        cell.TextAlignment = align;
    }

    public static void BindCell(XRTableCell cell, string expression, DevExpress.XtraPrinting.TextAlignment align = DevExpress.XtraPrinting.TextAlignment.MiddleLeft)
    {
        cell.TextAlignment = align;
        cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expression));
    }

    /// <summary>Expression that formats a nullable numeric field, blank when null.</summary>
    public static string Num(string field, string fmt = "0.##") =>
        $"Iif(IsNull([{field}]), '', FormatString('{{0:{fmt}}}', [{field}]))";

    /// <summary>Expression that formats a nullable date field, blank when null.</summary>
    public static string Date(string field, string fmt = "dd.MM.yyyy HH:mm:ss") =>
        $"Iif(IsNull([{field}]), '', FormatString('{{0:{fmt}}}', [{field}]))";

    /// <summary>Expression that shows a text field or a dash when empty.</summary>
    public static string Text(string field) =>
        $"Iif(IsNullOrEmpty([{field}]), '\u2014', [{field}])";
}

/// <summary>Simplified alignment enum so report code reads clearly.</summary>
internal enum TextAlignmentEx
{
    TopLeft, TopCenter, TopRight,
    MiddleLeft, MiddleCenter, MiddleRight,
}
}
