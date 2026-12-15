using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>Saatin yanındaki simgeye sağ tıklayınca açılan, temaya uyan menü (Windows'un düz menüsü yerine).</summary>
    public partial class TepsiMenusu : Window
    {
        bool _kapaniyor;
        DateTime _acilis;

        public TepsiMenusu(string altBaslik)
        {
            InitializeComponent();
            AltBaslik.Text = altBaslik;
            // Tepsi simgesine tıklandığında Windows odağı bir an görev çubuğuna / gizli simgeler paneline geri verir.
            // Açılıştaki bu ilk odak kaybını yok sayıp menüyü tekrar öne alıyoruz; yoksa menü açılır açılmaz kapanırdı.
            Deactivated += (s, e) =>
            {
                if ((DateTime.Now - _acilis).TotalMilliseconds < 600)
                    Dispatcher.BeginInvoke(new Action(() => { if (!_kapaniyor) Yerel.OneGetir(this); }));
                else Kapat();
            };
            // Asıl kapanma: menünün dışına tıklanınca (odak durumundan bağımsız, her zaman çalışır)
            MasaustuTiklama.DisariTiklaninca(this, Kapat, dosyalardaAcikKal: false);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Kapat(); };
        }

        /// <param name="glif">Segoe Fluent Icons karakteri (ör. "\uE713" ayarlar)</param>
        public void Ekle(string glif, string metin, Action eylem)
        {
            var satir = new DockPanel();
            satir.Children.Add(Yazi(glif, 15, "Vurgu", true, new Thickness(0, 0, 12, 0)));
            satir.Children.Add(Yazi(metin, 13, "Yazi", false, new Thickness(0)));
            var b = new Button { Style = (Style)FindResource("Oge"), Content = satir };
            b.Click += (s, e) => { Kapat(); eylem(); };
            Ogeler.Children.Add(b);
        }

        public void Ayirici()
        {
            var b = new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4) };
            b.SetResourceReference(Border.BackgroundProperty, "YuzeyAcik");
            Ogeler.Children.Add(b);
        }

        /// <summary>Menünün içinde kaydırıcı (ör. video sesi).</summary>
        public void Kaydirici(string glif, string metin, double deger, Action<double> degisince)
        {
            var dp = new DockPanel { Margin = new Thickness(10, 6, 10, 8) };
            var yuzde = Yazi("", 11, "YaziSoluk", false, new Thickness(8, 0, 0, 0));
            yuzde.Width = 40; yuzde.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(yuzde, Dock.Right);
            dp.Children.Add(yuzde);
            dp.Children.Add(Yazi(glif, 15, "Vurgu", true, new Thickness(0, 0, 12, 0)));
            var sp = new StackPanel();
            sp.Children.Add(Yazi(metin, 13, "Yazi", false, new Thickness(0)));
            var k = new Slider { Minimum = 0, Maximum = 1, Value = deger, Margin = new Thickness(0, 4, 0, 0) };
            Action yaz = () => yuzde.Text = k.Value <= 0.001 ? "Sessiz" : "%" + Math.Round(k.Value * 100);
            k.ValueChanged += (s, e) => { yaz(); degisince(e.NewValue); };
            yaz();
            sp.Children.Add(k);
            dp.Children.Add(sp);
            Ogeler.Children.Add(dp);
        }

        TextBlock Yazi(string metin, double boyut, string renk, bool simge, Thickness kenar)
        {
            var t = new TextBlock { Text = metin, FontSize = boyut, VerticalAlignment = VerticalAlignment.Center, Margin = kenar };
            if (simge) { t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); t.Width = 18; }
            t.SetResourceReference(TextBlock.ForegroundProperty, renk);
            return t;
        }

        /// <summary>Fare imlecinin hemen üstünde (tepsi simgesinin yanında) açar.</summary>
        public void Ac()
        {
            var fare = System.Windows.Forms.Control.MousePosition;
            Left = -10000; Top = -10000;
            Show();
            UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(this);
            double x = fare.X / dpi.DpiScaleX, y = fare.Y / dpi.DpiScaleY;
            var a = SystemParameters.WorkArea;
            Left = Math.Max(a.Left, Math.Min(x - ActualWidth + 14, a.Right - ActualWidth + 14));
            Top = Math.Max(a.Top, Math.Min(y - ActualHeight + 14, a.Bottom - ActualHeight + 14));
            _acilis = DateTime.Now;
            Yerel.OneGetir(this);
            var yumusak = new CubicEase { EasingMode = EasingMode.EaseOut };
            Kayma.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = yumusak });
            Kart.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        }

        public void Kapat()
        {
            if (_kapaniyor) return;
            _kapaniyor = true;
            Close();
        }
    }
}
