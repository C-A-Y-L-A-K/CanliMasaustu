using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>
    /// Tüm ekranı kaplayan seçim katmanı. Kullanıcı masaüstünde dikdörtgen, elips, serbest şekil ya da çokgen çizer.
    /// Diğer kısayolların alanları kesik çizgiyle gösterilir; onlarla çakışan bir şekil kabul edilmez.
    /// </summary>
    public partial class AlanSecici : Window
    {
        readonly List<KeyValuePair<string, Sekil>> _digerleri; // pencere koordinatlarında
        readonly List<Point> _noktalar = new List<Point>();    // serbest çizim / çokgen noktaları
        Point _bas;
        bool _ciziyor;
        Sekil _sekil;                                           // şu an ekranda duran şekil (pencere koordinatı)

        static readonly Brush Normal = new SolidColorBrush(Color.FromRgb(0x7A, 0xA2, 0xF7));
        static readonly Brush Hatali = new SolidColorBrush(Color.FromRgb(0xFF, 0x60, 0x60));

        /// <summary>Seçilen şekil, ekran (DIP) koordinatlarında.</summary>
        internal Sekil Secim { get; private set; }

        SekilTuru Mod
        {
            get
            {
                if (ModElips.IsChecked == true) return SekilTuru.Elips;
                if (ModDikdortgen.IsChecked == true) return SekilTuru.Dikdortgen;
                return SekilTuru.Cokgen; // serbest ve çokgen ikisi de çokgen olarak saklanır
            }
        }

        internal AlanSecici(string baslik, Sekil onceki, IEnumerable<KeyValuePair<string, Sekil>> digerleri)
        {
            InitializeComponent();
            Baslik.Text = baslik;
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            Cursor = Cursors.Cross;

            Func<Point, Point> pencereye = p => new Point(p.X - Left, p.Y - Top);
            _digerleri = (digerleri ?? Enumerable.Empty<KeyValuePair<string, Sekil>>())
                .Select(d => new KeyValuePair<string, Sekil>(d.Key, d.Value.Donustur(pencereye))).ToList();
            foreach (var d in _digerleri) DigeriCiz(d.Key, d.Value);

            if (onceki != null)
            {
                Goster(onceki.Donustur(pencereye));
                if (onceki.Tur == SekilTuru.Elips) ModElips.IsChecked = true;
                else if (onceki.Tur == SekilTuru.Cokgen) ModSerbest.IsChecked = true;
            }
            else Goster(null);
            YardimYaz();

            KeyDown += Tus;
            MouseLeftButtonDown += FareBas;
            MouseMove += FareHareket;
            MouseLeftButtonUp += FareBirak;
            Loaded += (s, e) => Activate();
        }

        // ---------- Modlar ----------

        void Mod_Degisti(object s, RoutedEventArgs e)
        {
            if (Yardim == null) return; // InitializeComponent sırasında
            _noktalar.Clear();
            _ciziyor = false;
            CokgenCizgi.Points.Clear();
            Uyari.Visibility = Visibility.Collapsed;
            YardimYaz();
        }

        void YardimYaz()
        {
            if (ModCokgen.IsChecked == true)
                Yardim.Text = "Köşelere tek tek tıklayın · Bitirmek için ilk noktaya tıklayın, çift tıklayın ya da Enter\nBackspace: son noktayı sil · Esc: iptal";
            else if (ModSerbest.IsChecked == true)
                Yardim.Text = "Fareye basılı tutup şeklin etrafını çizin (ör. kalenin silüeti) · Bırakınca kapanır\nEsc: iptal";
            else
                Yardim.Text = "Fareyle sürükleyerek çizin · Shift: " + (ModElips.IsChecked == true ? "tam daire" : "kare") + " · Esc: iptal";
        }

        bool UstKarttaMi(MouseEventArgs e)
        {
            var p = e.GetPosition(UstKart);
            return p.X >= 0 && p.Y >= 0 && p.X <= UstKart.ActualWidth && p.Y <= UstKart.ActualHeight;
        }

        // ---------- Fare ----------

        void FareBas(object s, MouseButtonEventArgs e)
        {
            if (UstKarttaMi(e)) return; // mod düğmeleri
            Uyari.Visibility = Visibility.Collapsed;
            var p = e.GetPosition(this);

            if (ModCokgen.IsChecked == true)
            {
                // İlk noktaya yakın tık ya da çift tık: şekli kapat
                if (_noktalar.Count >= 3 && (e.ClickCount == 2 || (p - _noktalar[0]).Length < 12)) { CokgeniBitir(); return; }
                if (e.ClickCount == 2) return;
                _noktalar.Add(p);
                CokgenCiz(p);
                return;
            }

            _bas = p;
            _ciziyor = true;
            _noktalar.Clear();
            if (ModSerbest.IsChecked == true) _noktalar.Add(p);
            CaptureMouse();
        }

        void FareHareket(object s, MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (ModCokgen.IsChecked == true) { if (_noktalar.Count > 0) CokgenCiz(p); return; }
            if (!_ciziyor) return;

            if (ModSerbest.IsChecked == true)
            {
                if ((p - _noktalar[_noktalar.Count - 1]).Length >= 4) _noktalar.Add(p);
                if (_noktalar.Count >= 2) Goster(Sekil.Cokgen(_noktalar));
            }
            else Goster(KutuSekli(_bas, p));
        }

        void FareBirak(object s, MouseButtonEventArgs e)
        {
            if (!_ciziyor) return;
            _ciziyor = false;
            ReleaseMouseCapture();
            var p = e.GetPosition(this);
            Sekil sekil = ModSerbest.IsChecked == true ? (_noktalar.Count >= 3 ? Sekil.Cokgen(Seyrelt(_noktalar)) : null) : KutuSekli(_bas, p);
            Bitir(sekil);
        }

        void Tus(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { DialogResult = false; return; }
            if (ModCokgen.IsChecked != true) return;
            if (e.Key == Key.Enter && _noktalar.Count >= 3) CokgeniBitir();
            else if (e.Key == Key.Back && _noktalar.Count > 0)
            {
                _noktalar.RemoveAt(_noktalar.Count - 1);
                CokgenCiz(Mouse.GetPosition(this));
            }
        }

        // ---------- Şekiller ----------

        Sekil KutuSekli(Point a, Point b)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) // kare / tam daire
            {
                double k = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
                b = new Point(a.X + Math.Sign(b.X - a.X) * k, a.Y + Math.Sign(b.Y - a.Y) * k);
            }
            var r = new Rect(a, b);
            return ModElips.IsChecked == true ? Sekil.Elips(r) : Sekil.Dikdortgen(r);
        }

        void CokgenCiz(Point fare)
        {
            CokgenCizgi.Points = new PointCollection(_noktalar.Concat(new[] { fare }));
            if (_noktalar.Count >= 3) Goster(Sekil.Cokgen(_noktalar));
            OlcuYazi.Text = _noktalar.Count + " nokta" + (_noktalar.Count >= 3 ? " · bitirmek için ilk noktaya tıkla" : "");
            Olcu.Visibility = Visibility.Visible;
            Canvas.SetLeft(Olcu, fare.X + 14); Canvas.SetTop(Olcu, fare.Y + 14);
        }

        void CokgeniBitir()
        {
            var sekil = Sekil.Cokgen(_noktalar);
            _noktalar.Clear();
            CokgenCizgi.Points.Clear();
            Bitir(sekil);
        }

        /// <summary>Serbest çizimdeki çok sık noktaları azaltır (kayıt dosyası şişmesin).</summary>
        static List<Point> Seyrelt(List<Point> n)
        {
            if (n.Count <= 120) return n.ToList();
            int adim = (int)Math.Ceiling(n.Count / 120.0);
            return n.Where((p, i) => i % adim == 0).ToList();
        }

        void Bitir(Sekil sekil)
        {
            if (sekil == null || sekil.Sinir.Width < 12 || sekil.Sinir.Height < 12) { Goster(_sekil); return; } // yanlışlıkla tık

            string cakisan = Cakisan(sekil);
            if (cakisan != null)
            {
                Goster(sekil);
                Uyari.Text = "⚠ Bu alan \"" + cakisan + "\" alanıyla çakışıyor. Başka bir yer çizin.";
                Uyari.Visibility = Visibility.Visible;
                Animasyon.Salla(Uyari);
                return; // kabul etme, yeniden çizsin
            }
            Secim = sekil.Donustur(p => new Point(p.X + Left, p.Y + Top));
            DialogResult = true;
        }

        string Cakisan(Sekil s)
        {
            foreach (var d in _digerleri) if (Sekil.Cakisir(s, d.Value)) return d.Key;
            return null;
        }

        void Goster(Sekil s)
        {
            _sekil = s;
            var tumu = new RectangleGeometry(new Rect(0, 0, Width, Height));
            if (s == null)
            {
                Karartma.Data = tumu;
                Onizleme.Data = null;
                Olcu.Visibility = Visibility.Collapsed;
                return;
            }
            var g = s.Geometri();
            Karartma.Data = new CombinedGeometry(GeometryCombineMode.Exclude, tumu, g);
            Onizleme.Data = g;

            string cakisan = Cakisan(s);
            Onizleme.Stroke = cakisan == null ? Normal : Hatali;
            var r = s.Sinir;
            if (ModCokgen.IsChecked != true)
            {
                OlcuYazi.Text = cakisan == null ? Math.Round(r.Width) + " × " + Math.Round(r.Height) : "⚠ " + cakisan + " ile çakışıyor";
                Olcu.Visibility = Visibility.Visible;
                Canvas.SetLeft(Olcu, r.X); Canvas.SetTop(Olcu, Math.Max(0, r.Y - 24));
            }
        }

        void DigeriCiz(string ad, Sekil s)
        {
            Digerleri.Children.Add(new Path
            {
                Data = s.Geometri(),
                Stroke = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)), StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 3, 3 }, Fill = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF))
            });
            var etiket = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xDD, 0x18, 0x1A, 0x24)), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock { Text = ad, Foreground = Brushes.White, FontSize = 11 }
            };
            Canvas.SetLeft(etiket, s.Sinir.X); Canvas.SetTop(etiket, s.Sinir.Bottom + 3);
            Digerleri.Children.Add(etiket);
        }
    }
}
