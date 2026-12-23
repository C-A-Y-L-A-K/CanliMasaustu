<div align="center">

<img src="docs/logo.png" width="120" alt="Canlı Masaüstü logosu"/>

# Canlı Masaüstü (Live Desktop)

**Masaüstünü sadece bir duvar kağıdı olmaktan çıkaran, etkileşimli bir Windows uygulaması.**

Duvar kağıdındaki bir nesneye tıkla → gizli cebin açılsın. Kenara git → simge şeridi kayarak çıksın.
Boşta kal → ekran yumuşakça bulanıklaşıp saate dönüşsün.

[![Son sürüm](https://img.shields.io/github/v/release/C-A-Y-L-A-K/CanliMasaustu?label=s%C3%BCr%C3%BCm&color=7AA2F7)](../../releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows11&logoColor=white)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF-6A2C91)
![Diller](https://img.shields.io/badge/diller-T%C3%BCrk%C3%A7e%20%7C%20English-38D9C9)
[![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-green)](LICENSE)

[**⬇ İndir**](../../releases/latest) · [Özellikler](#-özellikler) · [Kurulum](#-kurulum) · [Kullanım](#-kullanım) · [Kaldırma](#%EF%B8%8F-kaldırma) · [Derleme](#%EF%B8%8F-kaynaktan-derleme) · [🇬🇧 English](README.md)

</div>

---

## ✨ Özellikler

| | Özellik | Ne yapar? |
|---|---|---|
| 🎯 | **Gizli alanlar** | Masaüstünde istediğin bir yeri (dikdörtgen, daire, serbest çizim ya da çokgen — ör. duvar kağıdındaki bir şeklin silüeti) seçersin. O alana tıklayınca bir panel açılır. Alanlar **tamamen görünmezdir**: simgeleri engellemez, varlıkları belli olmaz. |
| 🔒 | **Gizli cep** | İçine bıraktığın dosya ve klasörler masaüstünden kaybolur; dışarı sürükleyerek geri alırsın. Diğer paneller gibi başlığından tutup taşıyabilirsin. |
| 🛡️ | **Şifreli kasa** | Dosyaları **AES‑256** ile şifreleyip saklar; dosya adları bile şifrelidir. 5 dakika işlem yapılmazsa kendiliğinden kilitlenir. Şifreyi mi unuttun? **4 kurtarma resminle** yenisini belirle. |
| 🗂️ | **Yan şerit** | Ekranın kenarında ince bir tutamak. Fareyi götürünce simge şeridi açılır: **Pinler**, **Yapılacaklar**, **Notlar** ve **Müzik**. Sağ, sol ya da üst kenara sürükleyip taşıyabilirsin. |
| 🎵 | **Müzik** | **YouTube Music** panelin içinde çalar; **Spotify** ise bilgisayardaki Spotify uygulamasını yönetir (oynat/duraklat, şarkı geçişi, uygulamaya özel ses). Müzik çalarken duvar kağıdı videosunun sesi otomatik kısılır. |
| 📁 | **Klasör kısayolları** | Bir alana tıklayınca sık kullandığın klasörler kutucuklar halinde açılır. |
| 🎮 | **Oyun başlatıcı** | **Steam** ve **Epic Games**'te yüklü oyunlarını kapak resimleriyle listeler, tek tıkla başlatır. Yeni yüklenen oyunları kendiliğinden bulur. |
| 🎬 | **Video duvar kağıdı** | Masaüstü simgelerinin arkasında video oynatır, sesi ayarlanabilir. |
| 🌙 | **Ekran koruyucu** | Boşta kalınca görüntü yavaşça bulanıklaşır, büyük bir saat ve tarih belirir. Tam ekran oyun/video açıkken devreye girmez. |
| 🎨 | **Temalar** | 8 hazır tema (6 koyu, 2 açık) ve ayarlanabilir panel opaklığı; anında uygulanır. |
| 🌐 | **İki dil** | Türkçe ve İngilizce; tepsi menüsünden ya da kurulum sihirbazından istediğin an değiştirilir. |

Bunların yanında: animasyonlu paneller, temaya uyan tepsi menüsü, Windows ile otomatik başlama ve temiz bir kaldırma programı.

## 📸 Ekran görüntüleri

<table>
  <tr>
    <td align="center" width="50%"><img src="docs/tr/setup.png"/><br/><sub>İlk açılışta kurulum sihirbazı</sub></td>
    <td align="center" width="25%"><img src="docs/tr/side-strip.png"/><br/><sub>Yan şerit ve Yapılacaklar</sub></td>
    <td align="center" width="25%"><img src="docs/tr/tray-menu.png"/><br/><sub>Tepsi menüsü</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/tr/games.png"/><br/><sub>Oyun başlatıcı</sub></td>
    <td align="center"><img src="docs/tr/vault-lock.png"/><br/><sub>Şifreli kasa</sub></td>
    <td align="center"><img src="docs/tr/vault-recovery.png"/><br/><sub>Resimlerle şifre kurtarma</sub></td>
  </tr>
</table>

<p align="center"><img src="docs/tr/screensaver.png" width="760"/><br/><sub>Ekran koruyucu: duvar kağıdın bulanıklaşır, üstünde saat ve tarih</sub></p>

## 📥 Kurulum

1. [**Sürümler**](../../releases/latest) sayfasından **`LiveDesktop-Setup-X.Y.Z.exe`** dosyasını indir.
2. Çalıştır ve **Kur**'a tıkla. Program yalnızca senin kullanıcı hesabına (yönetici izni gerekmeden) `%LOCALAPPDATA%\Programs\Live Desktop` klasörüne kurulur; Başlat menüsüne, istersen masaüstüne kısayol ve Windows **Ayarlar → Uygulamalar** listesine kayıt eklenir.
3. Canlı Masaüstü açılır ve **kurulum sihirbazı** gelir.

**Gereksinimler:** Windows 10 veya 11 · .NET Framework 4.8 (Windows'ta hazır gelir) · Microsoft Edge WebView2 Runtime (Windows 11'de hazır gelir; yalnızca müzik paneli için gerekir).

> İmzasız bir uygulama olduğu için Windows SmartScreen ilk açılışta uyarı verebilir: **Ek bilgi → Yine de çalıştır**.

**Güncelleme:** Yeni kurulum dosyasını çalıştır. Yüklü sürümü (1.x dahil) bulur, kapatır, aynı klasörde günceller ve yeni sürümün kullanmadığı eski dosyaları siler. Ayarların, gizli alanların, notların, cebin ve kasan korunur.

**Taşınabilir:** Her sürümde ayrıca bir `LiveDesktop-vX.Y.Z-win.zip` bulunur. İstediğin klasöre çıkarıp `LiveDesktop.exe`'yi çalıştırabilirsin.

## 🧭 Kullanım

**1 · Özellikleri seç.** Sihirbazda istediğin özellikleri, arka planı (Windows duvar kağıdı ya da video) ve dili seç.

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

### 🔑 Kasa şifresini kurtarma

Kasayı ilk açtığında karışık dizilmiş **9 resimden 4'ünü sırayla** seçersin (güneş, ay, yıldız, kalp, oyun kolu, müzik, ev, kamera, uçak). Şifreyi unutursan kilit ekranında **Şifremi unuttum**'a bas, aynı 4 resme aynı sırayla tıkla ve yeni bir şifre belirle. Dosyaların yerinde kalır.

- Resimler her seferinde farklı yerlerde durur; omzunun üstünden bakan biri yerlerini ezberleyemez.
- 5 yanlış denemeden sonra kurtarma 5 dakika kapanır (şifren yine çalışır).
- Resimleri daha sonra kasadaki 🖼 düğmesiyle değiştirebilirsin.

### Kısayollar

| Nerede | Ne yapar |
|---|---|
| Gizli alana tıkla | Panel açılır; tekrar tıkla → kapanır |
| Ekran kenarındaki tutamak | Üstüne gel → yan şerit açılır |
| Yan şeridin başındaki ⠿ | Sürükle → kenar boyunca ya da başka kenara taşı |
| Panellerde `Esc` | Paneli kapatır |
| Tepsi simgesine sağ tık | Menü (dil, müzik, kasa, oyunlar, video sesi, çıkış…) |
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
- **Şifreli kasada** dosya varsa açık bir uyarı çıkar; onaylamadan kaldırma başlamaz. Önce dosyaları kasadan çıkarmayı unutma.
- Program klasörüne kendi koyduğun dosyalara dokunulmaz.

## 🔐 Gizlilik ve güvenlik

- Tüm veriler bilgisayarında, `%LOCALAPPDATA%\CanliMasaustu` klasöründe tutulur. Hiçbir şey bir yere gönderilmez.
- **Kasa:** Dosyalar AES‑256 (CBC) ile şifrelenir ve HMAC‑SHA256 ile kurcalanmaya karşı korunur. Dosyaları rastgele bir veri anahtarı şifreler; bu anahtar, şifrenden (PBKDF2‑SHA256, 200.000 tur) ve ayarladıysan kurtarma resimlerinden (PBKDF2‑SHA256, 300.000 tur) türetilen anahtarlarla sarılarak saklanır. Ne şifre ne de resimler hiçbir yerde saklanmaz.
- **Kurtarma resimleri hakkında:** 3.024 farklı sıra vardır. Program içinde her deneme yaklaşık 2 saniye sürer ve deneme sayısı sınırlıdır; ancak kasa dosyalarını kopyalayan biri bunları bilgisayar dışında çok daha hızlı deneyebilir. Resimler meraklı göz karşısında korur; asıl koruma şifrendir. Bunu istemiyorsan sorulduğunda **Şimdi değil**'i seç.
- **Gizli cep şifreli değildir.** Dosyaları gizli bir klasöre taşır; önemli dosyalar için kasayı kullan.
- Kasaya atılan bir dosyanın aslı normal yolla silinir; özel kurtarma araçları diskten geri getirebilir.
- Kasadan bir dosya **açıldığında**, normal programların kullanabilmesi için şifresiz bir kopyası gizli bir geçici klasöre çıkarılır. Orada yaptığın değişiklikler birkaç saniye içinde kasaya geri şifrelenir; hiçbir program kopyayı kullanmadığında kopya silinir.

## 🎵 Müzik hakkında

- **YouTube Music**, panelin içinde sitenin kendi arayüzüyle çalışır. Hesabınla giriş yapabilirsin; **YouTube Premium** varsa reklam çıkmaz.
- **Spotify** şarkıları kopya korumalıdır (DRM) ve gömülü tarayıcıda çalınamaz. Bu yüzden panel bilgisayarındaki **Spotify uygulamasına** bağlanır: çalan şarkıyı gösterir, oynat/duraklat ve şarkı geçişi yapar.

## 🛠️ Kaynaktan derleme

1. **Visual Studio 2022**'yi ".NET masaüstü geliştirme" iş yüküyle kur.
2. Depoyu klonla ve `LiveDesktop.sln`'i aç.
3. **F5**. WebView2 NuGet paketi ilk derlemede otomatik indirilir.

```powershell
git clone https://github.com/C-A-Y-L-A-K/CanliMasaustu.git
```

## 📄 Lisans

[MIT Lisansı](LICENSE) ile yayınlanmıştır.

Kod İngilizcedir; proje yapısı ve çalışma şekli için [İngilizce README](README.md#project-structure)'ye bak. Sürüm geçmişi: [CHANGELOG.md](CHANGELOG.md).
