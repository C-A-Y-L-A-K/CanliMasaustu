using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;

namespace Wallpaper.Core
{
    class Gorev : INotifyPropertyChanged
    {
        string _metin; bool _tamam;
        public string Metin { get { return _metin; } set { _metin = value; Bildir("Metin"); } }
        public bool Tamam { get { return _tamam; } set { _tamam = value; Bildir("Tamam"); } }
        public event PropertyChangedEventHandler PropertyChanged;
        void Bildir(string ad) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(ad)); }
    }

    /// <summary>Yan paneldeki yapılacaklar listesi ve not defteri (AppData'da düz metin dosyaları).</summary>
    static class Notlar
    {
        static readonly string GorevDosyasi = Path.Combine(Veri.Klasor, "yapilacaklar.txt");
        static readonly string NotDosyasi = Path.Combine(Veri.Klasor, "notlar.txt");

        public static List<Gorev> Gorevler()
        {
            if (!File.Exists(GorevDosyasi)) return new List<Gorev>();
            return File.ReadAllLines(GorevDosyasi, Encoding.UTF8).Where(l => l.Length > 2)
                .Select(l => new Gorev { Tamam = l[0] == '1', Metin = l.Substring(2) }).ToList();
        }

        public static void GorevleriKaydet(IEnumerable<Gorev> g)
        {
            File.WriteAllLines(GorevDosyasi, g.Select(x => (x.Tamam ? "1" : "0") + "\t" + x.Metin.Replace("\r", " ").Replace("\n", " ")), Encoding.UTF8);
        }

        public static string Not { get { return File.Exists(NotDosyasi) ? File.ReadAllText(NotDosyasi, Encoding.UTF8) : ""; } }
        public static void NotKaydet(string metin) { File.WriteAllText(NotDosyasi, metin, Encoding.UTF8); }
    }
}
