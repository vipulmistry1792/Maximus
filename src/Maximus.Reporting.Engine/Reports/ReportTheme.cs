using System;
using System.Drawing;

namespace Maximus.Reporting.Engine.Reports
{
    public sealed class ReportThemeOptions
    {
        public string PrimaryColorHex { get; set; } = "#0F172A";
        public string AccentColorHex { get; set; } = "#2563EB";
        public string HeaderFillHex { get; set; } = "#F1F5F9";
        public string ZebraRowHex { get; set; } = "#F8FAFC";
        public string LineColorHex { get; set; } = "#CBD5E1";
        public string AlarmColorHex { get; set; } = "#DC2626";
        public string WarningFillHex { get; set; } = "#FEF2F2";
        public string FontFamily { get; set; } = "Segoe UI";
        public float CoverTitleFontSize { get; set; } = 20f;
        public float SectionHeadingFontSize { get; set; } = 10.5f;
        public float BodyFontSize { get; set; } = 8.5f;
        public float ColumnHeaderFontSize { get; set; } = 8.0f;
        public int MarginLeft { get; set; } = 40;
        public int MarginRight { get; set; } = 40;
        public int MarginTop { get; set; } = 40;
        public int MarginBottom { get; set; } = 40;
    }

    public sealed class ResolvedReportTheme
    {
        public Color Primary { get; }
        public Color Accent { get; }
        public Color HeaderFill { get; }
        public Color ZebraRow { get; }
        public Color Line { get; }
        public Color Alarm { get; }
        public Color WarningFill { get; }
        public Color White { get; } = Color.White;
        public Color Muted { get; } = Color.FromArgb(100, 116, 139);
        public string FontFamily { get; }
        public Font CoverTitleFont { get; }
        public Font SectionHeadingFont { get; }
        public Font ColumnHeaderFont { get; }
        public Font BodyFont { get; }
        public Font BodyBoldFont { get; }
        public Font FooterFont { get; }
        public ReportThemeOptions Options { get; }

        public ResolvedReportTheme(ReportThemeOptions? options = null)
        {
            Options = options ?? new ReportThemeOptions();
            Primary = ParseHex(Options.PrimaryColorHex, Color.FromArgb(15, 23, 42));
            Accent = ParseHex(Options.AccentColorHex, Color.FromArgb(37, 99, 235));
            HeaderFill = ParseHex(Options.HeaderFillHex, Color.FromArgb(241, 245, 249));
            ZebraRow = ParseHex(Options.ZebraRowHex, Color.FromArgb(248, 250, 252));
            Line = ParseHex(Options.LineColorHex, Color.FromArgb(203, 213, 225));
            Alarm = ParseHex(Options.AlarmColorHex, Color.FromArgb(220, 38, 38));
            WarningFill = ParseHex(Options.WarningFillHex, Color.FromArgb(254, 242, 242));

            FontFamily = string.IsNullOrWhiteSpace(Options.FontFamily) ? "Segoe UI" : Options.FontFamily;
            CoverTitleFont = new Font(FontFamily, Options.CoverTitleFontSize, FontStyle.Bold);
            SectionHeadingFont = new Font(FontFamily, Options.SectionHeadingFontSize, FontStyle.Bold);
            ColumnHeaderFont = new Font(FontFamily, Options.ColumnHeaderFontSize, FontStyle.Bold);
            BodyFont = new Font(FontFamily, Options.BodyFontSize, FontStyle.Regular);
            BodyBoldFont = new Font(FontFamily, Options.BodyFontSize, FontStyle.Bold);
            FooterFont = new Font(FontFamily, 7.5f, FontStyle.Regular);
        }

        public static Color ParseHex(string? hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            try
            {
                return ColorTranslator.FromHtml(hex!.Trim());
            }
            catch
            {
                return fallback;
            }
        }
    }
}
