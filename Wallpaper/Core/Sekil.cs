using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Wallpaper.Core
{
    enum SekilTuru { Dikdortgen, Elips, Cokgen }

    /// <summary>
    /// Kullanıcının masaüstünde çizdiği alan: dikdörtgen, elips (daire) ya da serbest şekil/çokgen (ör. kale silüeti).
    /// Noktalar ekrana ORANLA (0..1) saklanır; böylece çözünürlük değişse de alan yerinde kalır.
    /// Dikdörtgen ve elips için Noktalar = [sol-üst, sağ-alt]; çokgen için köşe noktaları.
    /// </summary>
    class Sekil
    {
        public SekilTuru Tur;
        public List<Point> Noktalar = new List<Point>();

        public static Sekil Dikdortgen(Rect r) { return new Sekil { Tur = SekilTuru.Dikdortgen, Noktalar = { r.TopLeft, r.BottomRight } }; }
        public static Sekil Elips(Rect r) { return new Sekil { Tur = SekilTuru.Elips, Noktalar = { r.TopLeft, r.BottomRight } }; }
        public static Sekil Cokgen(IEnumerable<Point> n) { return new Sekil { Tur = SekilTuru.Cokgen, Noktalar = n.ToList() }; }

        public Rect Sinir
        {
            get
            {
                if (Noktalar.Count == 0) return Rect.Empty;
                double x1 = Noktalar.Min(p => p.X), y1 = Noktalar.Min(p => p.Y), x2 = Noktalar.Max(p => p.X), y2 = Noktalar.Max(p => p.Y);
                return new Rect(x1, y1, x2 - x1, y2 - y1);
            }
        }

        public bool Icerir(Point p)
        {
            var s = Sinir;
            if (!s.Contains(p)) return false;
            switch (Tur)
            {
                case SekilTuru.Dikdortgen: return true;
                case SekilTuru.Elips:
                    double rx = s.Width / 2, ry = s.Height / 2;
                    if (rx <= 0 || ry <= 0) return false;
                    double dx = (p.X - (s.X + rx)) / rx, dy = (p.Y - (s.Y + ry)) / ry;
                    return dx * dx + dy * dy <= 1;
                default: // ışın atma (ray casting)
                    bool ic = false;
                    for (int i = 0, j = Noktalar.Count - 1; i < Noktalar.Count; j = i++)
                    {
                        Point a = Noktalar[i], b = Noktalar[j];
                        if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) ic = !ic;
                    }
                    return ic;
            }
        }

        /// <summary>İki şekil çakışıyor mu? Ortak sınır kutusunda sık bir ızgarayla örnekleyerek bakar.</summary>
        public static bool Cakisir(Sekil a, Sekil b)
        {
            var k = Rect.Intersect(a.Sinir, b.Sinir);
            if (k.IsEmpty || k.Width <= 0 || k.Height <= 0) return false;
            const int n = 48;
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    var p = new Point(k.X + k.Width * i / n, k.Y + k.Height * j / n);
                    if (a.Icerir(p) && b.Icerir(p)) return true;
                }
            return false;
        }

        /// <summary>Her noktayı dönüştürülmüş yeni bir şekil (ör. oran → ekran).</summary>
        public Sekil Donustur(Func<Point, Point> f) { return new Sekil { Tur = Tur, Noktalar = Noktalar.Select(f).ToList() }; }

        public Geometry Geometri()
        {
            var s = Sinir;
            switch (Tur)
            {
                case SekilTuru.Dikdortgen: return new RectangleGeometry(s, 6, 6);
                case SekilTuru.Elips: return new EllipseGeometry(s);
                default:
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(Noktalar[0], true, true);
                        c.PolyLineTo(Noktalar.Skip(1).ToList(), true, true);
                    }
                    g.Freeze();
                    return g;
            }
        }

        // ----- Kaydetme biçimi: "d|x;y x;y"  "e|x;y x;y"  "p|x;y x;y x;y ..." -----
        public string Yazi()
        {
            string t = Tur == SekilTuru.Dikdortgen ? "d" : Tur == SekilTuru.Elips ? "e" : "p";
            return t + "|" + string.Join(" ", Noktalar.Select(p =>
                p.X.ToString("0.#####", CultureInfo.InvariantCulture) + ";" + p.Y.ToString("0.#####", CultureInfo.InvariantCulture)));
        }

        public static Sekil Coz(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                if (!s.Contains("|")) // eski sürüm: "x;y;g;y" dikdörtgen
                {
                    var p = s.Split(';').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    return Dikdortgen(new Rect(p[0], p[1], p[2], p[3]));
                }
                var parca = s.Split('|');
                var noktalar = parca[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => n.Split(';'))
                    .Select(n => new Point(double.Parse(n[0], CultureInfo.InvariantCulture), double.Parse(n[1], CultureInfo.InvariantCulture)))
                    .ToList();
                var tur = parca[0] == "d" ? SekilTuru.Dikdortgen : parca[0] == "e" ? SekilTuru.Elips : SekilTuru.Cokgen;
                return new Sekil { Tur = tur, Noktalar = noktalar };
            }
            catch { return null; }
        }
    }
}
