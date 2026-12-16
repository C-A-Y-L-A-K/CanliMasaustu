using System;
using System.Threading.Tasks;
using System.Windows;

namespace Kaldir
{
    public partial class KaldirPenceresi : Window
    {
        readonly Kaldirici _k;

        internal KaldirPenceresi(Kaldirici k)
        {
            InitializeComponent();
            _k = k;

            int cep = k.CeptekiOgeSayisi;
            CepiTasi.Content = "Gizli cepteki " + cep + " öğeyi masaüstüne taşı (\"Gizli Cepten Çıkanlar\" klasörü)";
            CepiTasi.Visibility = cep > 0 ? Visibility.Visible : Visibility.Collapsed;
            NotlariKaydet.Visibility = k.NotVar ? Visibility.Visible : Visibility.Collapsed;

            int kasa = k.KasadakiOgeSayisi;
            KasaUyari.Visibility = kasa > 0 ? Visibility.Visible : Visibility.Collapsed;
            KasaMetin.Text = "⚠ Şifreli kasada " + kasa + " öğe var. Kaldırınca bunlar KALICI OLARAK silinir ve geri getirilemez. " +
                             "Saklamak istiyorsan önce Vazgeç'e bas, Canlı Masaüstü'nü açıp kasadan dosyaları \"masaüstüne çıkar\".";
            KaldirDugme.IsEnabled = kasa == 0;
        }

        /// <summary>Test için: kullanıcı Kaldır'a basmış gibi davranır, bitince pencereyi kapatır.</summary>
        internal void OtomatikKaldir()
        {
            _otomatik = true;
            Kaldir_Tik(null, null);
        }
        bool _otomatik;

        void KasaOnay_Degisti(object s, RoutedEventArgs e) { KaldirDugme.IsEnabled = KasaOnay.IsChecked == true; }
        void Vazgec_Tik(object s, RoutedEventArgs e) { Close(); }

        async void Kaldir_Tik(object s, RoutedEventArgs e)
        {
            // Seçenekleri, bölümü gizlemeden ÖNCE oku (gizlenen bölümdeki kutular "görünmüyor" sayılırdı → cep taşınmazdı)
            bool cep = CepiTasi.Visibility == Visibility.Visible && CepiTasi.IsChecked == true;
            bool not = NotlariKaydet.Visibility == Visibility.Visible && NotlariKaydet.IsChecked == true;
            OnayAlani.Visibility = Visibility.Collapsed;
            IlerlemeAlani.Visibility = Visibility.Visible;
            AltBaslik.Text = "Kaldırılıyor…";
            _k.Ilerleme += m => Dispatcher.Invoke(() => Durum.Text = m);

            var kalan = await Task.Run(() => _k.Kaldir(cep, not));

            Cubuk.IsIndeterminate = false; Cubuk.Value = 100;
            AltBaslik.Text = "Kaldırma tamamlandı.";
            if (kalan.Count == 0)
            {
                Durum.Text = "✓ Canlı Masaüstü ve tüm verileri kaldırıldı.";
                Sonuc.Text = (cep ? "Gizli cepteki dosyaların masaüstündeki \"Gizli Cepten Çıkanlar\" klasöründe. " : "") +
                             (not ? "Notların masaüstüne kaydedildi. " : "") + "Bu pencereyi kapatınca kaldırma programı da kendini siler.";
            }
            else
            {
                Durum.Text = "Kaldırma bitti, ancak bazı öğeler silinemedi (açık olabilirler):";
                Sonuc.Text = string.Join("\n", kalan) + "\n\nBilgisayarı yeniden başlattıktan sonra bunları elle silebilirsin.";
            }
            KapatDugme.Visibility = Visibility.Visible;
            if (_otomatik) Close();
        }
    }
}
