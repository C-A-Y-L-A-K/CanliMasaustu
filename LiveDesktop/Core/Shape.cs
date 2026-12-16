using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace LiveDesktop.Core
{
    enum ShapeKind { Rectangle, Ellipse, Polygon }

    /// <summary>
    /// An area drawn by the user on the desktop: rectangle, ellipse (circle) or a free-form polygon (e.g. a castle outline).
    /// Points are stored RELATIVE to the screen (0..1), so the area stays in place when the resolution changes.
    /// Rectangle and ellipse: Points = [top-left, bottom-right]; polygon: its corner points.
    /// </summary>
    class Shape
    {
        public ShapeKind Kind;
        public List<Point> Points = new List<Point>();

        public static Shape Rectangle(Rect r) { return new Shape { Kind = ShapeKind.Rectangle, Points = { r.TopLeft, r.BottomRight } }; }
        public static Shape Ellipse(Rect r) { return new Shape { Kind = ShapeKind.Ellipse, Points = { r.TopLeft, r.BottomRight } }; }
        public static Shape Polygon(IEnumerable<Point> points) { return new Shape { Kind = ShapeKind.Polygon, Points = points.ToList() }; }

        // The bounding box is cached: Contains() runs on every click and thousands of times during overlap checks.
        Rect _bounds; List<Point> _boundsList; int _boundsCount = -1;

        public Rect Bounds
        {
            get
            {
                if (_boundsList == Points && _boundsCount == Points.Count) return _bounds;
                _boundsList = Points; _boundsCount = Points.Count;
                if (Points.Count == 0) return _bounds = Rect.Empty;
                double x1 = double.MaxValue, y1 = double.MaxValue, x2 = double.MinValue, y2 = double.MinValue;
                foreach (var p in Points)
                {
                    if (p.X < x1) x1 = p.X; if (p.X > x2) x2 = p.X;
                    if (p.Y < y1) y1 = p.Y; if (p.Y > y2) y2 = p.Y;
                }
                return _bounds = new Rect(x1, y1, x2 - x1, y2 - y1);
            }
        }

        public bool Contains(Point p)
        {
            var b = Bounds;
            if (!b.Contains(p)) return false;
            switch (Kind)
            {
                case ShapeKind.Rectangle: return true;
                case ShapeKind.Ellipse:
                    double rx = b.Width / 2, ry = b.Height / 2;
                    if (rx <= 0 || ry <= 0) return false;
                    double dx = (p.X - (b.X + rx)) / rx, dy = (p.Y - (b.Y + ry)) / ry;
                    return dx * dx + dy * dy <= 1;
                default: // ray casting
                    bool inside = false;
                    for (int i = 0, j = Points.Count - 1; i < Points.Count; j = i++)
                    {
                        Point a = Points[i], c = Points[j];
                        if ((a.Y > p.Y) != (c.Y > p.Y) && p.X < (c.X - a.X) * (p.Y - a.Y) / (c.Y - a.Y) + a.X) inside = !inside;
                    }
                    return inside;
            }
        }

        /// <summary>Do two shapes overlap? Samples a dense grid over the shared bounding box.</summary>
        public static bool Overlaps(Shape a, Shape b)
        {
            var k = Rect.Intersect(a.Bounds, b.Bounds);
            if (k.IsEmpty || k.Width <= 0 || k.Height <= 0) return false;
            const int n = 48;
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    var p = new Point(k.X + k.Width * i / n, k.Y + k.Height * j / n);
                    if (a.Contains(p) && b.Contains(p)) return true;
                }
            return false;
        }

        /// <summary>A new shape with every point transformed (e.g. ratio -> screen).</summary>
        public Shape Transform(Func<Point, Point> f) { return new Shape { Kind = Kind, Points = Points.Select(f).ToList() }; }

        public Geometry ToGeometry()
        {
            var b = Bounds;
            if (b.IsEmpty) return Geometry.Empty;
            switch (Kind)
            {
                case ShapeKind.Rectangle: return new RectangleGeometry(b, 6, 6);
                case ShapeKind.Ellipse: return new EllipseGeometry(b);
                default:
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(Points[0], true, true);
                        c.PolyLineTo(Points.Skip(1).ToList(), true, true);
                    }
                    g.Freeze();
                    return g;
            }
        }

        // ----- Storage format: "d|x;y x;y"  "e|x;y x;y"  "p|x;y x;y x;y ..." -----
        public string Serialize()
        {
            string t = Kind == ShapeKind.Rectangle ? "d" : Kind == ShapeKind.Ellipse ? "e" : "p";
            return t + "|" + string.Join(" ", Points.Select(p =>
                p.X.ToString("0.#####", CultureInfo.InvariantCulture) + ";" + p.Y.ToString("0.#####", CultureInfo.InvariantCulture)));
        }

        public static Shape Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                if (!s.Contains("|")) // very old format: "x;y;w;h" rectangle
                {
                    var p = s.Split(';').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    return Rectangle(new Rect(p[0], p[1], p[2], p[3]));
                }
                var parts = s.Split('|');
                var points = parts[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => n.Split(';'))
                    .Select(n => new Point(double.Parse(n[0], CultureInfo.InvariantCulture), double.Parse(n[1], CultureInfo.InvariantCulture)))
                    .ToList();
                var kind = parts[0] == "d" ? ShapeKind.Rectangle : parts[0] == "e" ? ShapeKind.Ellipse : ShapeKind.Polygon;
                if (points.Count < (kind == ShapeKind.Polygon ? 3 : 2)) return null; // corrupt entry
                return new Shape { Kind = kind, Points = points };
            }
            catch { return null; }
        }
    }
}
