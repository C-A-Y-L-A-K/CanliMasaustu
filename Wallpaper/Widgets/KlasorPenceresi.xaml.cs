using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>Klasör kısayolu alanına tıklayınca açılan, birden fazla klasör tutan hızlı erişim paneli.</summary>
    public partial class KlasorPenceresi : Window
    {
        readonly List<string> _klasorler;
        Point _merkez = new Point(0.5, 1);
        bool _kapaniyor;

        internal KlasorPenceresi(List<string> klasorler)
        {
            InitializeComponent();
            _klasorler = klasorler;
            SourceInitialized += (s, e) => Yerel.MasaustuneSabitle(this);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Kapat(); };
            Drop += Birakildi;
            MasaustuTiklama.DisariTiklaninca(this, Kapat, dosyalardaAcikKal: true);
        }

        public void AcYaninda(Rect yer)
        {
            if (IsVisible && !_kapaniyor) { Kapat(); return; }
            // Tek klasör varsa panel açmadan doğrudan aç
            if (_klasorler.Count == 1) { KlasoruAc(_klasorler[0]); return; }
            _kapaniyor = false;
            Tag = "serbest";
            _merkez = Animasyon.Yerlestir(this, yer);
            Yenile();
            Show();
            Yerel.OneGetir(this);
            Animasyon.Belir(Panel, _merkez);
        }

        void Yenile()
        {
            Liste.ItemsSource = _klasorler.Select(Oge.Olustur).ToList();
            Bilgi.Text = _klasorler.Count + " klasör";
            Animasyon.SirayaDiz(Liste);
        }

        void Kaydet() { Veri.Yaz("klasorler", string.Join("|", _klasorler)); }

        static void KlasoruAc(string yol)
        {
            if (Directory.Exists(yol)) System.Diagnostics.Process.Start("explorer.exe", "\"" + yol + "\"");
            else MessageBox.Show(yol + "\n\nBu klasör artık yok. Ayarlardan ya da sağ tık menüsünden listeden kaldırabilirsin.", "Klasör bulunamadı");
        }

        void Birakildi(object sender, DragEventArgs e)
        {
            var yollar = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (yollar == null) return;
            foreach (var yol in yollar.Where(Directory.Exists))
                if (!_klasorler.Any(k => string.Equals(k, yol, StringComparison.OrdinalIgnoreCase))) _klasorler.Add(yol);
            Kaydet();
            Yenile();
        }

        Oge Secili { get { return Liste.SelectedItem as Oge; } }

        void Liste_Tik(object s, MouseButtonEventArgs e)
        {
            var oge = (e.OriginalSource as FrameworkElement)?.DataContext as Oge;
            if (oge == null) return;
            KlasoruAc(oge.Yol);
            Kapat();
        }

        void Ac_Tik(object s, RoutedEventArgs e) { if (Secili != null) KlasoruAc(Secili.Yol); }

        void Kaldir_Tik(object s, RoutedEventArgs e)
        {
            if (Secili == null) return;
            _klasorler.Remove(Secili.Yol);
            Kaydet();
            Yenile();
        }

        void Kapat_Tik(object s, RoutedEventArgs e) { Kapat(); }

        void Kapat()
        {
            if (!IsVisible || _kapaniyor) return;
            _kapaniyor = true;
            Animasyon.Kaybol(Panel, _merkez, () =>
            {
                if (!_kapaniyor) return;
                _kapaniyor = false;
                Tag = null;
                Hide();
            });
        }
    }
}
