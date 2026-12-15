using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Wallpaper.Core
{
    class Tema
    {
        public string Ad;
        public Color Arka;   // panel zemini
        public Color Vurgu;  // kenarlık, düğme, seçim rengi
        public Color Yazi;   // metin
        public bool Acik;    // açık (aydınlık) tema mı

        public Tema(string ad, string arka, string vurgu, string yazi, bool acik = false)
        {
            Ad = ad; Acik = acik;
            Arka = (Color)ColorConverter.ConvertFromString(arka);
            Vurgu = (Color)ColorConverter.ConvertFromString(vurgu);
            Yazi = (Color)ColorConverter.ConvertFromString(yazi);
        }
    }

    /// <summary>
    /// Tema renkleri uygulama kaynaklarına (Application.Resources) yazılır. Tüm pencereler bu renklere
    /// DynamicResource ile bağlı olduğundan tema değişince her şey anında, yeniden başlatmadan güncellenir.
    /// Yeni tema eklemek için Liste'ye bir satır eklemek yeterli.
    /// </summary>
    static class Temalar
    {
        public static readonly List<Tema> Liste = new List<Tema>
        {
            new Tema("Gece Mavisi", "#181A24", "#7AA2F7", "#FFFFFF"),
            new Tema("Gün Batımı",  "#1F1510", "#FFB347", "#FFF4E6"),
            new Tema("Creeper",     "#0F1A10", "#5FD068", "#F0FFF0"),
            new Tema("Mor Neon",    "#1A1025", "#C77DFF", "#FAF0FF"),
            new Tema("Kızıl",       "#1E1012", "#FF6B6B", "#FFF0F0"),
            new Tema("Okyanus",     "#0E1A20", "#38D9C9", "#EFFFFD"),
            new Tema("Buz",         "#F4F7FB", "#3B82F6", "#1A1F2B", true),
            new Tema("Kum",         "#FAF5EC", "#D08A2E", "#2B2118", true),
        };

        public const string Varsayilan = "Gece Mavisi";

        public static Tema Bul(string ad) { return Liste.FirstOrDefault(t => t.Ad == ad) ?? Liste[0]; }

        /// <param name="saydamlik">Panel zemininin opaklığı, 0.5–1.</param>
        public static void Uygula(string ad, double saydamlik)
        {
            var t = Bul(ad);
            saydamlik = Math.Max(0.5, Math.Min(1, saydamlik));
            var r = Application.Current.Resources;

            r["PanelArka"]    = Fırca(t.Arka, saydamlik);
            r["PencereArka"]  = Fırca(t.Arka, 0.96);
            r["PencereDuz"]   = Fırca(t.Arka, 1);    // saydam olmayan pencereler (müzik paneli) için
            r["TutamakArka"]  = Fırca(t.Arka, 0.55);
            r["Vurgu"]        = Fırca(t.Vurgu, 1);
            r["VurguKoyu"]    = Fırca(Koyult(t.Vurgu, t.Acik ? 0.9 : 0.78), 1);
            r["VurguYumusak"] = Fırca(t.Vurgu, 0.2);
            r["Kenarlik"]     = Fırca(t.Vurgu, 0.35);
            r["Yazi"]         = Fırca(t.Yazi, 1);
            r["YaziSoluk"]    = Fırca(t.Yazi, 0.62);
            r["YaziCokSoluk"] = Fırca(t.Yazi, 0.45);
            r["Yuzey"]        = Fırca(t.Yazi, 0.07);
            r["YuzeyAcik"]    = Fırca(t.Yazi, 0.13);
        }

        static SolidColorBrush Fırca(Color c, double opaklik)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opaklik), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        static Color Koyult(Color c, double k)
        {
            return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
        }
    }
}
