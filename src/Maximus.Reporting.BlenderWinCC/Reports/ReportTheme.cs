using System;
using System.Drawing;
using Maximus.Reporting.BlenderWinCC.Configuration;

namespace Maximus.Reporting.BlenderWinCC.Reports
{
    /// <summary>
    /// The report palette, aligned with the platform design tokens or customized
    /// dynamically via the [Theme] section in Maximus.Reporting.BlenderWinCC.ini.
    /// </summary>
    public static class ReportTheme
    {
        private static Color _navy = ColorTranslator.FromHtml("#1e293b");
        private static Color _slate = ColorTranslator.FromHtml("#475569");
        private static Color _line = ColorTranslator.FromHtml("#e2e8f0");
        private static Color _headerFill = ColorTranslator.FromHtml("#f1f5f9");
        private static Color _accent = ColorTranslator.FromHtml("#2563eb");
        private static Color _alarm = ColorTranslator.FromHtml("#dc2626");
        private static Color _zebraFill = ColorTranslator.FromHtml("#f8fafc");
        private static string _fontFamily = "Segoe UI";

        public static Color Navy => _navy;
        public static Color Slate => _slate;
        public static Color Line => _line;
        public static Color HeaderFill => _headerFill;
        public static Color Accent => _accent;
        public static Color Ok { get; } = ColorTranslator.FromHtml("#16a34a");
        public static Color Warn { get; } = ColorTranslator.FromHtml("#ea580c");
        public static Color Alarm => _alarm;
        public static Color AlarmFill { get; } = ColorTranslator.FromHtml("#fee2e2");
        public static Color ZebraFill => _zebraFill;
        public static Color White { get; } = Color.White;

        public static string FontFamily => _fontFamily;

        public static Font Title { get; private set; } = new Font("Segoe UI", 15f, FontStyle.Bold);
        public static Font Subtitle { get; private set; } = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static Font SectionHeading { get; private set; } = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static Font ColumnHeader { get; private set; } = new Font("Segoe UI", 8f, FontStyle.Bold);
        public static Font Body { get; private set; } = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        public static Font BodyBold { get; private set; } = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        public static Font Footer { get; private set; } = new Font("Segoe UI", 7.5f, FontStyle.Regular);
        public static Font Signature { get; private set; } = new Font("Segoe UI", 8.5f, FontStyle.Regular);

        // ---- WinCC-matched batch report ----
        public static Font CoverTitle { get; private set; } = new Font("Segoe UI", 20f, FontStyle.Bold);
        public static Font CoverLine { get; private set; } = new Font("Segoe UI", 11f, FontStyle.Regular);
        public static Font PageTitle { get; private set; } = new Font("Segoe UI", 11f, FontStyle.Bold);
        public static Font EmptyNotice { get; private set; } = new Font("Segoe UI", 8f, FontStyle.Italic);

        /// <summary>Apply customized styling from [Theme] in INI.</summary>
        public static void ApplyTheme(ReportingOptions.ThemeOptions theme)
        {
            if (theme == null) return;
            try { if (!string.IsNullOrWhiteSpace(theme.PrimaryColor)) _navy = ColorTranslator.FromHtml(theme.PrimaryColor); } catch { }
            try { if (!string.IsNullOrWhiteSpace(theme.AccentColor)) _accent = ColorTranslator.FromHtml(theme.AccentColor); } catch { }
            try { if (!string.IsNullOrWhiteSpace(theme.HeaderFillColor)) _headerFill = ColorTranslator.FromHtml(theme.HeaderFillColor); } catch { }
            try { if (!string.IsNullOrWhiteSpace(theme.ZebraRowColor)) _zebraFill = ColorTranslator.FromHtml(theme.ZebraRowColor); } catch { }
            try { if (!string.IsNullOrWhiteSpace(theme.LineColor)) _line = ColorTranslator.FromHtml(theme.LineColor); } catch { }
            try { if (!string.IsNullOrWhiteSpace(theme.AlarmColor)) _alarm = ColorTranslator.FromHtml(theme.AlarmColor); } catch { }
            if (!string.IsNullOrWhiteSpace(theme.FontFamily)) _fontFamily = theme.FontFamily;

            var family = _fontFamily;
            Title = new Font(family, 15f, FontStyle.Bold);
            Subtitle = new Font(family, 9.5f, FontStyle.Regular);
            SectionHeading = new Font(family, theme.SectionHeadingFontSize > 0 ? theme.SectionHeadingFontSize : 10.5f, FontStyle.Bold);
            ColumnHeader = new Font(family, theme.ColumnHeaderFontSize > 0 ? theme.ColumnHeaderFontSize : 8f, FontStyle.Bold);
            Body = new Font(family, theme.BodyFontSize > 0 ? theme.BodyFontSize : 8.5f, FontStyle.Regular);
            BodyBold = new Font(family, theme.BodyFontSize > 0 ? theme.BodyFontSize : 8.5f, FontStyle.Bold);
            Footer = new Font(family, 7.5f, FontStyle.Regular);
            Signature = new Font(family, 8.5f, FontStyle.Regular);
            CoverTitle = new Font(family, theme.CoverTitleFontSize > 0 ? theme.CoverTitleFontSize : 20f, FontStyle.Bold);
            CoverLine = new Font(family, 11f, FontStyle.Regular);
            PageTitle = new Font(family, 11f, FontStyle.Bold);
            EmptyNotice = new Font(family, 8f, FontStyle.Italic);
        }
    }
}
