using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace LiveDesktop.Core
{
    class Theme
    {
        public string Id;          // stored in the settings (original Turkish name, kept for existing installs)
        public string EnglishName;
        public Color Background;   // panel background
        public Color Accent;       // borders, buttons, selection
        public Color Text;
        public bool IsLight;

        public string Name { get { return Lang.T(Id, EnglishName); } }

        public Theme(string id, string englishName, string background, string accent, string text, bool isLight = false)
        {
            Id = id; EnglishName = englishName; IsLight = isLight;
            Background = (Color)ColorConverter.ConvertFromString(background);
            Accent = (Color)ColorConverter.ConvertFromString(accent);
            Text = (Color)ColorConverter.ConvertFromString(text);
        }
    }

    /// <summary>
    /// Theme colors are written into the application resources. Every window binds to them with DynamicResource,
    /// so a theme change updates everything instantly without a restart. Adding a theme is one line in All.
    /// </summary>
    static class Themes
    {
        public static readonly List<Theme> All = new List<Theme>
        {
            new Theme("Gece Mavisi", "Midnight Blue", "#181A24", "#7AA2F7", "#FFFFFF"),
            new Theme("Gün Batımı",  "Sunset",        "#1F1510", "#FFB347", "#FFF4E6"),
            new Theme("Creeper",     "Creeper",       "#0F1A10", "#5FD068", "#F0FFF0"),
            new Theme("Mor Neon",    "Purple Neon",   "#1A1025", "#C77DFF", "#FAF0FF"),
            new Theme("Kızıl",       "Crimson",       "#1E1012", "#FF6B6B", "#FFF0F0"),
            new Theme("Okyanus",     "Ocean",         "#0E1A20", "#38D9C9", "#EFFFFD"),
            new Theme("Buz",         "Ice",           "#F4F7FB", "#3B82F6", "#1A1F2B", true),
            new Theme("Kum",         "Sand",          "#FAF5EC", "#D08A2E", "#2B2118", true),
        };

        public const string Default = "Gece Mavisi";

        public static Theme Find(string id) { return All.FirstOrDefault(t => t.Id == id) ?? All[0]; }

        /// <param name="opacity">Panel background opacity, 0.5–1.</param>
        public static void Apply(string id, double opacity)
        {
            var t = Find(id);
            opacity = Math.Max(0.5, Math.Min(1, opacity));
            var r = Application.Current.Resources;

            r["PanelBg"]     = Brush(t.Background, opacity);
            r["WindowBg"]    = Brush(t.Background, 0.96);
            r["WindowSolid"] = Brush(t.Background, 1);    // for non-transparent windows (music panel)
            r["HandleBg"]    = Brush(t.Background, 0.55);
            r["Accent"]      = Brush(t.Accent, 1);
            r["AccentDark"]  = Brush(Darken(t.Accent, t.IsLight ? 0.9 : 0.78), 1);
            r["AccentSoft"]  = Brush(t.Accent, 0.2);
            r["Outline"]     = Brush(t.Accent, 0.35);
            r["Text"]        = Brush(t.Text, 1);
            r["TextDim"]     = Brush(t.Text, 0.62);
            r["TextFaint"]   = Brush(t.Text, 0.45);
            r["Surface"]     = Brush(t.Text, 0.07);
            r["SurfaceHi"]   = Brush(t.Text, 0.13);
        }

        static SolidColorBrush Brush(Color c, double opacity)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        static Color Darken(Color c, double k)
        {
            return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
        }
    }
}
