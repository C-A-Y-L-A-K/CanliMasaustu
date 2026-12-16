<div align="center">

<img src="docs/logo.png" width="120" alt="Canlı Masaüstü logosu"/>

# Canlı Masaüstü

**Masaüstünü sadece bir duvar kağıdı olmaktan çıkaran, etkileşimli bir Windows uygulaması.**

Duvar kağıdındaki bir nesneye tıkla → gizli cebin açılsın. Kenara git → simge şeridi kayarak çıksın.
Boşta kal → ekran yumuşakça bulanıklaşıp saate dönüşsün.

![Windows 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows11&logoColor=white)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF-6A2C91)
![Dil](https://img.shields.io/badge/dil-T%C3%BCrk%C3%A7e-E30A17)

[**⬇ İndir**](../../releases/latest) · [Özellikler](#-özellikler) · [Kurulum](#-kurulum) · [Kullanım](#-kullanım) · [Kaldırma](#-kaldırma) · [Derleme](#-kaynaktan-derleme)

</div>

---

## ✨ Özellikler

| | Özellik | Ne yapar? |
|---|---|---|
| 🎯 | **Gizli alanlar** | Masaüstünde istediğin bir yeri (dikdörtgen, daire, serbest çizim ya da çokgen — ör. duvar kağıdındaki bir şeklin silüeti) seçersin. O alana tıklayınca bir panel açılır. Alanlar **tamamen görünmezdir**: simgeleri engellemez, varlıkları belli olmaz. |
| 🔒 | **Gizli cep** | İçine bıraktığın dosya ve klasörler masaüstünden kaybolur; dışarı sürükleyerek geri alırsın. |
| 🛡️ | **Şifreli kasa** | Dosyaları **AES‑256** ile şifreleyip saklar (anahtar şifreden PBKDF2 ile türetilir, şifre hiçbir yerde saklanmaz). Dosya adları bile şifrelidir. 5 dakika işlem yapılmazsa kendiliğinden kilitlenir. |
| 🗂️ | **Yan şerit** | Ekranın kenarında ince bir tutamak. Fareyi götürünce simge şeridi açılır: **Pinler**, **Yapılacaklar**, **Notlar** ve **Müzik**. Sağ, sol ya da üst kenara sürükleyip taşıyabilirsin. |
| 🎵 | **Müzik** | **YouTube Music** panelin içinde çalar; **Spotify** ise bilgisayardaki Spotify uygulamasını yönetir (oynat/duraklat, şarkı geçişi, uygulamaya özel ses). Müzik çalarken duvar kağıdı videosunun sesi otomatik kısılır. |
| 📁 | **Klasör kısayolları** | Bir alana tıklayınca sık kullandığın klasörler kutucuklar halinde açılır. |
| 🎮 | **Oyun başlatıcı** | Steam ve Epic Games'te yüklü oyunlarını kapak resimleriyle listeler, tek tıkla başlatır. Yeni yüklenen oyunları kendiliğinden bulur. |
| 🎬 | **Video duvar kağıdı** | Masaüstü simgelerinin arkasında video oynatır, sesi ayarlanabilir. |
| 🌙 | **Ekran koruyucu** | Boşta kalınca görüntü yavaşça bulanıklaşır, büyük bir saat ve tarih belirir. Fareyi oynatınca bulanıklık yumuşakça açılır. Tam ekran oyun/video açıkken devreye girmez. |
| 🎨 | **Temalar** | 8 hazır tema (6 koyu, 2 açık) ve ayarlanabilir panel opaklığı. Tema anında, yeniden başlatmadan uygulanır. |

Bunların yanında: animasyonlu paneller, temaya uyan tepsi menüsü ve Windows ile otomatik başlama.

## 📸 Ekran görüntüleri

<table>
  <tr>
    <td align="center"><img src="docs/kurulum.png" width="420"/><br/><sub>İlk açılışta kurulum sihirbazı</sub></td>
    <td align="center"><img src="docs/yan-serit.png" width="260"/><br/><sub>Yan şerit ve Yapılacaklar paneli</sub></td>
    <td align="center"><img src="docs/tepsi-menusu.png" width="200"/><br/><sub>Tepsi menüsü</sub></td>
  </tr>
</table>

<p align="center"><img src="docs/ekran-koruyucu.png" width="720"/><br/><sub>Ekran koruyucu: duvar kağıdın bulanıklaşır, üstünde saat ve tarih</sub></p>

## 📥 Kurulum

1. [**Sürümler**](../../releases/latest) sayfasından en son `CanliMasaustu-vX.Y.Z-win.zip` dosyasını indir.
2. İstediğin bir klasöre çıkar (ör. `Belgeler\CanliMasaustu`).
3. `CanliMasaustu.exe`'yi çalıştır. İlk açılışta **kurulum sihirbazı** gelir. Program kendini Windows **Ayarlar → Uygulamalar** listesine de ekler.

**Gereksinimler:** Windows 10 veya 11 · .NET Framework 4.8 (Windows'ta hazır gelir) · Microsoft Edge WebView2 Runtime (Windows 11'de hazır gelir; yalnızca müzik paneli için gerekir).

> İmzasız bir uygulama olduğu için Windows SmartScreen ilk açılışta uyarı verebilir: **Ek bilgi → Yine de çalıştır**.

## 🧭 Kullanım

**1 · Özellikleri seç.** Sihirbazda istediğin özellikleri işaretle, arka planı (Windows duvar kağıdı ya da video) seç.

**2 · Yerlerini çiz.** Her özellik için *Alanı seç*'e bas ve masaüstünde o özelliğin açılacağı yeri çiz. Örneğin duvar kağıdındaki kedinin üstünü. Dört çizim modu vardır:

| Mod | Nasıl? |
|---|---|
| ▭ Dikdörtgen | Sürükle (Shift: kare) |
| ◯ Daire / elips | Sürükle (Shift: tam daire) |
| ✏ Serbest çizim | Basılı tutup şeklin etrafını çiz |
| ⬡ Çokgen | Köşelere tek tek tıkla, ilk noktaya tıklayarak bitir |

Alanlar birbiriyle çakışamaz; diğer alanlar çizerken kesik çizgiyle gösterilir.

**3 · Görünümü seç.** Tema ve panel opaklığını ayarla, kurulumu tamamla.

Ayarları daha sonra **saatin yanındaki simgeye sağ tıklayıp → Ayarlar** ile değiştirebilirsin. Simge, Windows 11'de gizli simgeler alanında (**^**) olabilir.

### Kısayollar

| Nerede | Ne yapar |
|---|---|
| Gizli alana tıkla | Panel açılır; tekrar tıkla → kapanır |
| Ekran kenarındaki tutamak | Üstüne gel → yan şerit açılır |
| Yan şeridin başındaki ⠿ | Sürükle → kenar boyunca ya da başka kenara taşı |
| Panellerde `Esc` | Paneli kapatır |
| Tepsi simgesine sağ tık | Menü (müzik, kasa, oyunlar, video sesi, çıkış…) |
| Tepsi simgesine çift tık | Ayarlar |

## 🗑️ Kaldırma

Üç yoldan biriyle:

- Windows **Ayarlar → Uygulamalar → Yüklü uygulamalar → Canlı Masaüstü → Kaldır**
- Tepsi simgesine sağ tık → **Programı kaldır…**
- Program klasöründeki **`Uninstall.exe`**

Kaldırma programı Canlı Masaüstü'nü kapatır ve **her şeyi temizler**: program dosyaları, `%LOCALAPPDATA%\CanliMasaustu` (ayarlar, notlar, pinler, YouTube Music giriş bilgileri, gizli cep, kasa), geçici dosyalar, Windows ile başlama ve Uygulamalar kayıtları. Son olarak kendini de siler.

Veri kaybetmemen için:

- **Gizli cepteki dosyalar** silinmeden önce masaüstündeki *Gizli Cepten Çıkanlar* klasörüne taşınır (varsayılan).
- **Notlar ve yapılacaklar** istersen masaüstüne bir metin dosyası olarak kaydedilir.
- **Şifreli kasada** dosya varsa açık bir uyarı çıkar; onaylamadan kaldırma başlamaz. Önce programı açıp dosyaları kasadan çıkarmayı unutma.
- Program klasörüne kendi koyduğun dosyalara dokunulmaz.

## 🔐 Gizlilik ve güvenlik

- Tüm veriler bilgisayarında, `%LOCALAPPDATA%\CanliMasaustu` klasöründe tutulur. Hiçbir şey sunucuya gönderilmez.
- **Şifreli kasa:** Dosyalar AES‑256 (CBC) ile şifrelenir ve HMAC‑SHA256 ile kurcalanmaya karşı korunur. Anahtar, şifreden PBKDF2‑SHA256 (200.000 tur) ile türetilir. **DİKKAT: Şifreyi unutursan kasadaki dosyalar kurtarılamaz.**
- **Gizli cep şifreli değildir.** Dosyaları gizli bir klasöre taşır; önemli dosyalar için kasayı kullan.
- Kasaya atılan bir dosyanın aslı normal yolla silinir. Özel kurtarma araçları diskten geri getirebilir.

## 🎵 Müzik hakkında

- **YouTube Music**, panelin içinde sitenin kendi arayüzüyle çalışır. Hesabınla giriş yapabilirsin; **YouTube Premium** varsa reklam çıkmaz.
- **Spotify** şarkıları kopya korumalıdır (DRM) ve gömülü tarayıcıda çalınamaz. Bu yüzden panel, bilgisayarındaki **Spotify uygulamasına** bağlanır: çalan şarkıyı gösterir, oynat/duraklat ve şarkı geçişi yapar.

## 🛠️ Kaynaktan derleme

1. **Visual Studio 2022**'yi ".NET masaüstü geliştirme" iş yüküyle kur.
2. Depoyu klonla ve `Wallpaper.sln`'i aç.
3. **F5**. NuGet paketi (WebView2) ilk derlemede otomatik indirilir.

```powershell
git clone https://github.com/C-A-Y-L-A-K/CanliMasaustu.git
```

### Proje yapısı

```
Wallpaper/
├─ App.xaml(.cs)            Açılış, tepsi menüsü, pencerelerin kurulması
├─ MainWindow.xaml(.cs)     Simgelerin arkasında oynayan video duvar kağıdı
├─ Core/
│  ├─ MasaustuTiklama.cs    Masaüstü tıklamalarını dinleyen görünmez gizli alanlar
│  ├─ Sekil.cs              Dikdörtgen / elips / çokgen alanlar, çakışma kontrolü
│  ├─ Kasa.cs               AES-256 şifreli kasa
│  ├─ Oyunlar.cs            Steam ve Epic oyunlarını bulma
│  ├─ SesOturumu.cs         Uygulamaya özel ses (Windows Core Audio)
│  ├─ Temalar.cs            Tema renkleri
│  ├─ Yapilandirma.cs       Ayarlar
│  └─ Yerel.cs              Windows API: masaüstü katmanı, z-sırası, simgeler
└─ Widgets/                 Paneller: cep, kasa, yan şerit, müzik, oyunlar,
                            klasörler, ekran koruyucu, kurulum sihirbazı, tepsi menüsü
Kaldir/                     Uninstall.exe — programı ve tüm verilerini temizleyen kaldırıcı
```

### Nasıl çalışıyor?

- **Video duvar kağıdı**, Windows'un masaüstü simgelerinin arkasındaki `WorkerW` katmanına yerleştirilir.
- **Gizli alanlar** pencere değildir: fare tıklamaları düşük seviyeli bir kancayla (`WH_MOUSE_LL`) dinlenir. Tıklama çizilen şeklin içindeyse, doğrudan masaüstüne yapılmışsa ve altında simge yoksa (UI Automation ile kontrol edilir) panel açılır. Bu sayede masaüstü simgeleri ve sürükle-bırak normal çalışır.
- **Masaüstü bileşenleri** masaüstüne "sahipli" penceredir; bu yüzden diğer uygulamaların altında kalır ama Win+D ile birlikte görünür.

---

<div align="center"><sub>C-A-Y-L-A-K tarafından ❤️ ile yapıldı</sub></div>
