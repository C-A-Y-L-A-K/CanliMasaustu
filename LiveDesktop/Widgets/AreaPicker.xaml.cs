using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LiveDesktop.Core;
using Shape = LiveDesktop.Core.Shape;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// Full-screen selection layer. The user draws a rectangle, ellipse, freehand shape or polygon on the desktop.
    /// The other shortcuts' areas are shown with dashed outlines; a shape that overlaps them is not accepted.
    /// </summary>
    public partial class AreaPicker : Window
    {
        readonly List<KeyValuePair<string, Shape>> _others; // in window coordinates
        readonly List<Point> _points = new List<Point>();    // freehand / polygon points
        Point _start;
        bool _drawing;
        Shape _shape;                                        // the shape currently on screen (window coordinates)

        static readonly Brush Normal = new SolidColorBrush(Color.FromRgb(0x7A, 0xA2, 0xF7));
        static readonly Brush Invalid = new SolidColorBrush(Color.FromRgb(0xFF, 0x60, 0x60));

        /// <summary>The chosen shape, in screen (DIP) coordinates.</summary>
        internal Shape Selection { get; private set; }

        ShapeKind Mode
        {
            get
            {
                if (ModeEllipse.IsChecked == true) return ShapeKind.Ellipse;
                if (ModeRectangle.IsChecked == true) return ShapeKind.Rectangle;
                return ShapeKind.Polygon; // freehand and polygon are both stored as polygons
            }
        }

        internal AreaPicker(string title, Shape previous, IEnumerable<KeyValuePair<string, Shape>> others)
        {
            InitializeComponent();
            Heading.Text = title;
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            Cursor = Cursors.Cross;

            Func<Point, Point> toWindow = p => new Point(p.X - Left, p.Y - Top);
            _others = (others ?? Enumerable.Empty<KeyValuePair<string, Shape>>())
                .Select(d => new KeyValuePair<string, Shape>(d.Key, d.Value.Transform(toWindow))).ToList();
            foreach (var d in _others) DrawOther(d.Key, d.Value);

            if (previous != null)
            {
                ShowShape(previous.Transform(toWindow));
                if (previous.Kind == ShapeKind.Ellipse) ModeEllipse.IsChecked = true;
                else if (previous.Kind == ShapeKind.Polygon) ModeFreehand.IsChecked = true;
            }
            else ShowShape(null);
            WriteHelp();

            KeyDown += OnKey;
            MouseLeftButtonDown += OnMouseDown;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnMouseUp;
            Loaded += (s, e) => Activate();
        }

        // ---------- Modes ----------

        void Mode_Changed(object s, RoutedEventArgs e)
        {
            if (Help == null) return; // during InitializeComponent
            _points.Clear();
            _drawing = false;
            PolygonLine.Points.Clear();
            Warning.Visibility = Visibility.Collapsed;
            WriteHelp();
        }

        void WriteHelp()
        {
            if (ModePolygon.IsChecked == true)
                Help.Text = Lang.T("Köşelere tek tek tıklayın · Bitirmek için ilk noktaya tıklayın, çift tıklayın ya da Enter\nBackspace: son noktayı sil · Esc: iptal",
                                   "Click each corner · To finish, click the first point, double-click or press Enter\nBackspace: remove the last point · Esc: cancel");
            else if (ModeFreehand.IsChecked == true)
                Help.Text = Lang.T("Fareye basılı tutup şeklin etrafını çizin (ör. kalenin silüeti) · Bırakınca kapanır\nEsc: iptal",
                                   "Hold the mouse button and trace around the shape (e.g. a castle outline) · Release to close it\nEsc: cancel");
            else
                Help.Text = Lang.T("Fareyle sürükleyerek çizin · Shift: " + (ModeEllipse.IsChecked == true ? "tam daire" : "kare") + " · Esc: iptal",
                                   "Drag to draw · Shift: " + (ModeEllipse.IsChecked == true ? "perfect circle" : "square") + " · Esc: cancel");
        }

        bool OnTopCard(MouseEventArgs e)
        {
            var p = e.GetPosition(TopCard);
            return p.X >= 0 && p.Y >= 0 && p.X <= TopCard.ActualWidth && p.Y <= TopCard.ActualHeight;
        }

        // ---------- Mouse ----------

        void OnMouseDown(object s, MouseButtonEventArgs e)
        {
            if (OnTopCard(e)) return; // mode buttons
            Warning.Visibility = Visibility.Collapsed;
            var p = e.GetPosition(this);

            if (ModePolygon.IsChecked == true)
            {
                // A click near the first point or a double-click closes the shape
                if (_points.Count >= 3 && (e.ClickCount == 2 || (p - _points[0]).Length < 12)) { FinishPolygon(); return; }
                if (e.ClickCount == 2) return;
                _points.Add(p);
                DrawPolygon(p);
                return;
            }

            _start = p;
            _drawing = true;
            _points.Clear();
            if (ModeFreehand.IsChecked == true) _points.Add(p);
            CaptureMouse();
        }

        void OnMouseMove(object s, MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (ModePolygon.IsChecked == true) { if (_points.Count > 0) DrawPolygon(p); return; }
            if (!_drawing) return;

            if (ModeFreehand.IsChecked == true)
            {
                if ((p - _points[_points.Count - 1]).Length >= 4) _points.Add(p);
                if (_points.Count >= 2) ShowShape(Shape.Polygon(_points));
            }
            else ShowShape(BoxShape(_start, p));
        }

        void OnMouseUp(object s, MouseButtonEventArgs e)
        {
            if (!_drawing) return;
            _drawing = false;
            ReleaseMouseCapture();
            var p = e.GetPosition(this);
            Shape shape = ModeFreehand.IsChecked == true ? (_points.Count >= 3 ? Shape.Polygon(Thin(_points)) : null) : BoxShape(_start, p);
            Finish(shape);
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { DialogResult = false; return; }
            if (ModePolygon.IsChecked != true) return;
            if (e.Key == Key.Enter && _points.Count >= 3) FinishPolygon();
            else if (e.Key == Key.Back && _points.Count > 0)
            {
                _points.RemoveAt(_points.Count - 1);
                DrawPolygon(Mouse.GetPosition(this));
            }
        }

        // ---------- Shapes ----------

        Shape BoxShape(Point a, Point b)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) // square / perfect circle
            {
                double k = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
                b = new Point(a.X + Math.Sign(b.X - a.X) * k, a.Y + Math.Sign(b.Y - a.Y) * k);
            }
            var r = new Rect(a, b);
            return ModeEllipse.IsChecked == true ? Shape.Ellipse(r) : Shape.Rectangle(r);
        }

        void DrawPolygon(Point mouse)
        {
            PolygonLine.Points = new PointCollection(_points.Concat(new[] { mouse }));
            if (_points.Count >= 3) ShowShape(Shape.Polygon(_points));
            SizeLabelText.Text = Lang.T(_points.Count + " nokta" + (_points.Count >= 3 ? " · bitirmek için ilk noktaya tıkla" : ""),
                                      _points.Count + (_points.Count == 1 ? " point" : " points") + (_points.Count >= 3 ? " · click the first point to finish" : ""));
            SizeLabel.Visibility = Visibility.Visible;
            Canvas.SetLeft(SizeLabel, mouse.X + 14); Canvas.SetTop(SizeLabel, mouse.Y + 14);
        }

        void FinishPolygon()
        {
            var shape = Shape.Polygon(_points);
            _points.Clear();
            PolygonLine.Points.Clear();
            Finish(shape);
        }

        /// <summary>Reduces very dense freehand points (keeps the settings file small).</summary>
        static List<Point> Thin(List<Point> n)
        {
            if (n.Count <= 120) return n.ToList();
            int step = (int)Math.Ceiling(n.Count / 120.0);
            return n.Where((p, i) => i % step == 0).ToList();
        }

        void Finish(Shape shape)
        {
            if (shape == null || shape.Bounds.Width < 12 || shape.Bounds.Height < 12) { ShowShape(_shape); return; } // accidental click

            string overlap = Overlapping(shape);
            if (overlap != null)
            {
                ShowShape(shape);
                Warning.Text = Lang.T("⚠ Bu alan \"" + overlap + "\" alanıyla çakışıyor. Başka bir yer çizin.",
                                      "⚠ This area overlaps \"" + overlap + "\". Please draw somewhere else.");
                Warning.Visibility = Visibility.Visible;
                Animations.Shake(Warning);
                return; // not accepted: draw again
            }
            Selection = shape.Transform(p => new Point(p.X + Left, p.Y + Top));
            DialogResult = true;
        }

        string Overlapping(Shape s)
        {
            foreach (var d in _others) if (Shape.Overlaps(s, d.Value)) return d.Key;
            return null;
        }

        void ShowShape(Shape s)
        {
            _shape = s;
            var all = new RectangleGeometry(new Rect(0, 0, Width, Height));
            if (s == null)
            {
                Mask.Data = all;
                Preview.Data = null;
                SizeLabel.Visibility = Visibility.Collapsed;
                return;
            }
            var g = s.ToGeometry();
            Mask.Data = new CombinedGeometry(GeometryCombineMode.Exclude, all, g);
            Preview.Data = g;

            string overlap = Overlapping(s);
            Preview.Stroke = overlap == null ? Normal : Invalid;
            var r = s.Bounds;
            if (ModePolygon.IsChecked != true)
            {
                SizeLabelText.Text = overlap == null ? Math.Round(r.Width) + " × " + Math.Round(r.Height)
                                                   : Lang.T("⚠ " + overlap + " ile çakışıyor", "⚠ overlaps " + overlap);
                SizeLabel.Visibility = Visibility.Visible;
                Canvas.SetLeft(SizeLabel, r.X); Canvas.SetTop(SizeLabel, Math.Max(0, r.Y - 24));
            }
        }

        void DrawOther(string name, Shape s)
        {
            Others.Children.Add(new Path
            {
                Data = s.ToGeometry(),
                Stroke = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)), StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 3, 3 }, Fill = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF))
            });
            var label = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xDD, 0x18, 0x1A, 0x24)), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock { Text = name, Foreground = Brushes.White, FontSize = 11 }
            };
            Canvas.SetLeft(label, s.Bounds.X); Canvas.SetTop(label, s.Bounds.Bottom + 3);
            Others.Children.Add(label);
        }
    }
}
