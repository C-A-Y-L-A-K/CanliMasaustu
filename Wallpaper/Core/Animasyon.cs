using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Wallpaper.Core
{
    /// <summary>Paneller için ortak açılış/kapanış efektleri.</summary>
    static class Animasyon
    {
        static TimeSpan Ms(double ms) { return TimeSpan.FromMilliseconds(ms); }

        static void Hazirla(FrameworkElement e, Point merkez, out ScaleTransform olcek, out TranslateTransform kayma, out RotateTransform donme)
        {
            olcek = new ScaleTransform(1, 1);
            kayma = new TranslateTransform();
            donme = new RotateTransform();
            var grup = new TransformGroup();
            grup.Children.Add(olcek); grup.Children.Add(donme); grup.Children.Add(kayma);
            e.RenderTransformOrigin = merkez;
            e.RenderTransform = grup;
        }

        /// <summary>Panel, verilen köşeden (ör. kedinin olduğu yer) bulanıklıktan netleşerek, hafif yaylanarak büyür.</summary>
        public static void Belir(FrameworkElement e, Point merkez)
        {
            ScaleTransform olcek; TranslateTransform kayma; RotateTransform donme;
            Hazirla(e, merkez, out olcek, out kayma, out donme);
            var bulanik = new BlurEffect { Radius = 20 };
            e.Effect = bulanik;

            var yay = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut };
            var yumusak = new CubicEase { EasingMode = EasingMode.EaseOut };
            olcek.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.25, 1, Ms(480)) { EasingFunction = yay });
            olcek.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.15, 1, Ms(520)) { EasingFunction = yay });
            kayma.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(40, 0, Ms(480)) { EasingFunction = yumusak });
            donme.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(merkez.X < 0.5 ? -6 : 6, 0, Ms(520)) { EasingFunction = yay });
            e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(260)));
            var netles = new DoubleAnimation(20, 0, Ms(340)) { EasingFunction = yumusak };
            netles.Completed += (s, a) => e.Effect = null;
            bulanik.BeginAnimation(BlurEffect.RadiusProperty, netles);
        }

        /// <summary>Panel, geldiği köşeye doğru küçülüp bulanıklaşarak kaybolur.</summary>
        public static void Kaybol(FrameworkElement e, Point merkez, Action bitti)
        {
            ScaleTransform olcek; TranslateTransform kayma; RotateTransform donme;
            Hazirla(e, merkez, out olcek, out kayma, out donme);
            var bulanik = new BlurEffect { Radius = 0 };
            e.Effect = bulanik;

            var hizlan = new CubicEase { EasingMode = EasingMode.EaseIn };
            var sure = Ms(260);
            olcek.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.3, sure) { EasingFunction = hizlan });
            olcek.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.2, sure) { EasingFunction = hizlan });
            kayma.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, 30, sure) { EasingFunction = hizlan });
            bulanik.BeginAnimation(BlurEffect.RadiusProperty, new DoubleAnimation(0, 16, sure));
            var sol = new DoubleAnimation(1, 0, sure);
            sol.Completed += (s, a) => { e.Effect = null; if (bitti != null) bitti(); };
            e.BeginAnimation(UIElement.OpacityProperty, sol);
        }

        /// <summary>Listedeki öğeler sırayla, aşağıdan süzülerek gelir.</summary>
        public static void SirayaDiz(ItemsControl liste)
        {
            liste.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                for (int i = 0; i < liste.Items.Count; i++)
                {
                    var kap = liste.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
                    if (kap == null) continue;
                    var kayma = new TranslateTransform();
                    kap.RenderTransform = kayma;
                    var gecikme = Ms(120 + Math.Min(i, 20) * 35);
                    kap.Opacity = 0;
                    kap.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(260)) { BeginTime = gecikme });
                    kayma.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, Ms(380))
                    { BeginTime = gecikme, EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } });
                }
            }));
        }

        /// <summary>Yanlış şifre: sağa sola sallanma.</summary>
        public static void Salla(FrameworkElement e)
        {
            var kayma = new TranslateTransform();
            e.RenderTransform = kayma;
            var a = new DoubleAnimationUsingKeyFrames { Duration = Ms(420) };
            double[] d = { 0, -14, 12, -9, 7, -4, 2, 0 };
            for (int i = 0; i < d.Length; i++)
                a.KeyFrames.Add(new EasingDoubleKeyFrame(d[i], KeyTime.FromTimeSpan(Ms(i * 60))));
            kayma.BeginAnimation(TranslateTransform.XProperty, a);
        }

        /// <summary>
        /// Paneli alanın yanına yerleştirir; alanı KAPATMAZ (aynı yere tekrar tıklayıp kapatabilmek için).
        /// Öncelik: üstü → altı → sağı → solu. Animasyon merkezini (alana en yakın kenar) döndürür.
        /// </summary>
        public static Point Yerlestir(Window w, Rect alan)
        {
            var e = SystemParameters.WorkArea;
            const double bosluk = 8;
            bool sagda = alan.Left + alan.Width / 2 > e.Left + e.Width / 2;
            double yatay = Math.Max(e.Left, Math.Min(sagda ? alan.Right - w.Width : alan.Left, e.Right - w.Width));
            double dikey = Math.Max(e.Top, Math.Min(alan.Top + alan.Height / 2 - w.Height / 2, e.Bottom - w.Height));

            if (alan.Top - w.Height - bosluk >= e.Top)              { w.Left = yatay; w.Top = alan.Top - w.Height - bosluk; }
            else if (alan.Bottom + w.Height + bosluk <= e.Bottom)   { w.Left = yatay; w.Top = alan.Bottom + bosluk; }
            else if (alan.Right + w.Width + bosluk <= e.Right)      { w.Left = alan.Right + bosluk; w.Top = dikey; }
            else                                                    { w.Left = Math.Max(e.Left, alan.Left - w.Width - bosluk); w.Top = dikey; }

            // Animasyon, nesnenin olduğu noktadan başlasın
            double mx = (alan.Left + alan.Width / 2 - w.Left) / w.Width;
            double my = (alan.Top + alan.Height / 2 - w.Top) / w.Height;
            return new Point(Math.Max(0, Math.Min(1, mx)), Math.Max(0, Math.Min(1, my)));
        }
    }
}
