using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>
    /// Gizli cep: masaüstündeki gizli alana tıklayınca açılır. İçine bırakılan dosya/klasörler
    /// gizli bir klasöre taşınır ve masaüstünden kaybolur.
    /// Kapanma: başka yere tıklayınca (ama bir dosya/klasöre tıklanınca AÇIK kalır ki sürüklenebilsin),
    /// ✕, Esc ya da alana tekrar tıklayınca.
    /// </summary>
    public partial class CepPenceresi : Window
    {
        Point _basNoktasi;
        bool _surukluyor, _kapaniyor;
        Point _merkez = new Point(0.5, 1);

        public CepPenceresi()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Yerel.MasaustuneSabitle(this);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Kapat(); };
            Drop += Birakildi;
            MasaustuTiklama.DisariTiklaninca(this, () => { if (!_surukluyor) Kapat(); }, dosyalardaAcikKal: true);
        }

        bool AcikMi { get { return IsVisible && !_kapaniyor; } }

        /// <summary>Alanın yanında açar; açıksa kapatır.</summary>
        public void AcYaninda(Rect yer)
        {
            if (AcikMi) { Kapat(); return; }
            _kapaniyor = false;
            Tag = "serbest"; // açıkken normal pencere gibi davransın (masaüstü katmanına kilitlenmesin)
            _merkez = Animasyon.Yerlestir(this, yer);
            Yenile();
            Show();
            Yerel.OneGetir(this);
            Animasyon.Belir(Panel, _merkez);
        }

        void Kapat()
        {
            if (!AcikMi) return;
            _kapaniyor = true;
            Animasyon.Kaybol(Panel, _merkez, () =>
            {
                if (!_kapaniyor) return; // kapanırken yeniden açıldıysa
                _kapaniyor = false;
                Tag = null;
                Hide();
            });
        }

        void Yenile()
        {
            var ogeler = new DirectoryInfo(Veri.CepKlasoru).EnumerateFileSystemInfos()
                .OrderBy(f => f is FileInfo).ThenBy(f => f.Name)
                .Select(f => Oge.Olustur(f.FullName)).ToList();
            Liste.ItemsSource = ogeler;
            Bilgi.Text = ogeler.Count == 0 ? "Boş" : ogeler.Count + " öğe saklanıyor";
            Animasyon.SirayaDiz(Liste);
        }

        void Birakildi(object sender, DragEventArgs e)
        {
            var yollar = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (yollar == null) return;
            foreach (var yol in yollar)
            {
                if (Veri.IcindeMi(yol, Veri.CepKlasoru) || Path.GetPathRoot(yol) == yol) continue;
                try { Veri.Tasi(yol, Veri.CepKlasoru); }
                catch (Exception ex) { MessageBox.Show(yol + "\n\n" + ex.Message, "Cebe taşınamadı"); }
            }
            Yenile();
        }

        Oge Secili { get { return Liste.SelectedItem as Oge; } }

        void Liste_CiftTik(object s, MouseButtonEventArgs e) { if (Secili != null) Secili.Ac(); }
        void Ac_Tik(object s, RoutedEventArgs e) { if (Secili != null) Secili.Ac(); }

        void GeriCikar_Tik(object s, RoutedEventArgs e)
        {
            if (Secili == null) return;
            try { Veri.Tasi(Secili.Yol, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Geri çıkarılamadı"); }
            Yenile();
        }

        // Cepten dışarı (masaüstüne veya bir klasöre) sürükleyerek çıkarma
        void Liste_FareBas(object s, MouseButtonEventArgs e) { _basNoktasi = e.GetPosition(null); }

        void Liste_FareHareket(object s, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || Secili == null || _surukluyor) return;
            var fark = e.GetPosition(null) - _basNoktasi;
            if (Math.Abs(fark.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(fark.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            _surukluyor = true;
            AllowDrop = false;
            try
            {
                var veri = new DataObject(DataFormats.FileDrop, new[] { Secili.Yol });
                DragDrop.DoDragDrop(Liste, veri, DragDropEffects.Move | DragDropEffects.Copy);
            }
            finally { _surukluyor = false; AllowDrop = true; }
            Yenile();
        }

        void KlasoruAc_Tik(object s, RoutedEventArgs e) { new Oge { Yol = Veri.CepKlasoru }.Ac(); }
        void Kapat_Tik(object s, RoutedEventArgs e) { Kapat(); }
    }
}
