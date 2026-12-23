# Zenit

![Zenit](docs/banner.svg)

**Hızlı, sade ve modern Windows masaüstü tarayıcısı.** WinUI 3 arayüzü + WebView2 (Chromium) motoru.

[![Sürüm](https://img.shields.io/github/v/release/Lionapp1/Zenit?label=s%C3%BCr%C3%BCm&color=2B7FFF)](https://github.com/Lionapp1/Zenit/releases)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D4)
![.NET](https://img.shields.io/badge/.NET-8-512BD4)
![Arayüz](https://img.shields.io/badge/UI-WinUI%203-2B7FFF)
![Lisans](https://img.shields.io/badge/license-MIT-green)

---

## Öne çıkanlar

| Alan | Neler var |
| --- | --- |
| **Gezinme** | Çoklu sekme (her sekme kendi WebView2’si), sürükle-bırak sıralama, `Ctrl+T/W/L/R` kısayolları, sekme sağ tık menüsü (yenile, çoğalt, adresi kopyala, kapat, diğerlerini/sağdakileri kapat), oturum kalıcılığı |
| **Adres çubuğu** | Sade URL gösterimi (protokol ve son `/` gizli), odakta tam URL ve seçim, uzun URL ortadan kısaltma, kilit ikonu, favori yıldızı |
| **Gizlilik** | Reklam/izleyici alan adı engelleme (varsayılan açık), JavaScript’i engelleme, seçmeli tarama verisi temizliği, 256 MB disk önbellek sınırı |
| **Araçlar** | Bağlama duyarlı sağ tık menüsü, sekme sağ tık menüsü, bölge seçerek ekran görüntüsü, resmi panoya kopyalama, indirme bildirimleri, geçmiş, favoriler, “uygulama olarak yükle/kaldır” |
| **Eklentiler** | Zenit userscript sistemi + **Chrome eklentileri (WebView2)** + **Eklenti Mağazası**; 8 yerleşik eklenti, anında aç/kapat |
| **Görünüm** | Her zaman aydınlık: 4 ışık tonu (Berrak, Buz, Kum, Adaçayı), 4 vurgu rengi, buzlu cam üst bar, kompakt yerleşim |
| **Performans** | Arka plan sekmeleri askıya alınır, sekmeler tembel başlatılır, eklentiler hedefli tarama yapar, tek katman akrilik |

## Yerleşik eklentiler

| Eklenti | Ne yapar |
| --- | --- |
| YouTube Reklam Engelleyici | YouTube reklamlarını kaldırır ve atlar |
| YouTube Shorts Gizle | Shorts raflarını ve kısa video kartlarını gizler |
| Çerez Bildirimi Gizleyici | Yaygın çerez/onay katmanlarını kaldırır |
| Metin Kopyalama Kilidini Aç | Metin seçmeyi engelleyen sitelerde seçimi açar |
| Yukarı Çık Butonu | Uzun sayfalarda köşede “yukarı” butonu gösterir |
| En İyi Kalite Görsel İndir | X, Instagram, Threads, Pinterest’te en yüksek çözünürlüğü kullanır |
| Görünmeyen Videoları Duraklat | Ekrandan çıkan videoları duraklatır (CPU/pil tasarrufu) |
| X Sade Mod | X’te sponsorlu gönderileri, yan paneli ve Premium/Grok tanıtımlarını gizler |

Eklentiler `zenit://extensions` sayfasından yönetilir; değişiklik açık sayfalara anında uygulanır.

### Eklenti Mağazası

`Eklentiler` sayfasındaki **Eklenti Mağazası**, GitHub deposundaki [`store/catalog.json`](store/catalog.json) kataloğunu okur. Tek tıkla yüklenen eklentiler `%LOCALAPPDATA%\Zenit\Extensions` altına kurulur; kaldırınca hem dosyaları silinir hem açık sayfalardaki etkisi temizlenir. Katalog şu anda 4 seçilmiş eklenti içerir: Gece Okuyucu, Element Gizle, Görsel Büyütücü ve Okunaklı Metin.

### Chrome eklentileri

WebView2'nin yerel Chrome eklentisi desteği açıktır (`AreBrowserExtensionsEnabled`). Eklentiler sayfasından **Klasörden yükle** ile `manifest.json` içeren bir Chrome eklentisi klasörü (unpacked) seçilir; eklenti profil üzerinde kalıcı olarak yüklenir, aç/kapat ve kaldır işlemleri aynı sayfadan yapılır. **Chrome Web Store'u aç** düğmesi mağazayı yeni sekmede açar. Chrome eklentileri tüm sekmelerde ve uygulama modu penceresinde çalışır.

### Görünüm

`Ayarlar → Görünüm` bölümünde her zaman aydınlık tema üzerinde 4 seçenek bulunur ve değişiklikler anında uygulanır:

- **Işık teması:** Berrak, Buz, Kum, Adaçayı
- **Vurgu rengi:** Mavi, Mor, Yeşil, Turuncu
- **Buzlu cam üst bar:** akrilik efekti aç/kapat
- **Kompakt yerleşim:** daha ince araç çubuğu ve adres çubuğu

## Sağ tık menüsü

Bağlama göre değişir: bağlantı, resim/video/ses, seçili metin ve yazı alanı için doğru seçenekler. WebView2 bir bağlantı/medya bildirmezse sayfada imlecin altındaki öğe algılanır; sağ tıkı engelleyen sitelerde de çalışır.

Medya indirme iki aşamalıdır: sayfa içi `fetch` + blob; CORS engellerse WebView2 çerezleri ve referer ile ana uygulama indirir. Görseller ayrıca doğrudan panoya kopyalanabilir.

## Kurulum

[Releases](https://github.com/Lionapp1/Zenit/releases) sayfasından:

- **`Zenit-Setup.exe`** → kurulum (yönetici izni gerekmez, kullanıcı bazlı)
- **`Zenit-win-x64.zip`** → kurulum istemeyen taşınabilir sürüm (`Zenit.exe`)

Kurulum yeri: `%LOCALAPPDATA%\Programs\Zenit` · Kısayollar: Başlat menüsü (isteğe bağlı masaüstü)

> Kurulum paketi kod imzalı olmadığından Windows SmartScreen “Bilinmeyen yayıncı” uyarısı gösterebilir; **Yine de çalıştır** ile devam edilir.

Veriler: `%LOCALAPPDATA%\Zenit\` (WebView2 profili, `settings.json`, `session.json`, `history.json`, `bookmarks.json`, `downloads.json`, `apps.json`, `Extensions`).

**Kaldırma:** Windows Ayarlar → Uygulamalar → Zenit (veya kurulum klasöründeki `unins000.exe`).

## Geliştirme

Gereksinimler: Windows 10 (1809+) / Windows 11, .NET 8 SDK, Visual Studio 2022 (“Windows uygulama geliştirme” iş yükü) veya msbuild, Inno Setup 6 (kurulum paketi için).

```bash
git clone https://github.com/Lionapp1/Zenit.git
cd Zenit

dotnet publish src/Zenit/Zenit.csproj -c Release -r win-x64 --self-contained true \
  -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -o publish

# Kurulum paketi (Inno Setup kuruluysa)
ISCC.exe /DMyAppVersion=1.0.0 installer\Zenit.iss
```

## Eklenti geliştirme

Bir eklenti, `Extensions\<ad>\` klasöründe iki dosyadır:

```json
// manifest.json
{
  "name": "Eklenti Adı",
  "script": "content.js"
}
```

`content.js` standart bir userscript’tir (IIFE). Eklenti betiği her belgeye enjekte edilir; `window.__zenit.onDisable(fn)` ile kapatılınca temizlik yapabilir:

```js
(function () {
  'use strict';
  var timer = setInterval(doWork, 1000);
  if (window.__zenit) {
    window.__zenit.onDisable(function () { clearInterval(timer); });
  }
})();
```

Kullanıcı eklentileri: `%LOCALAPPDATA%\Zenit\Extensions`.

## Sürümleme ve yayın

`main` dalına push CI’yı çalıştırır; `v*` etiketi (ör. `v2.8.5`) push edildiğinde GitHub Release otomatik oluşturulur:

```bash
git tag v2.10.0 && git push origin v2.10.0
```

## Proje yapısı

```
Zenit/
├── .github/workflows/release.yml   # CI: derleme + kurulum paketi + release
├── docs/banner.svg                # README görseli
├── installer/Zenit.iss            # Inno Setup kurulum tanımı
├── src/Zenit/
│   ├── App.xaml(.cs)              # Uygulama girişi, uygulama modu
│   ├── MainWindow.xaml(.cs)       # Ana pencere
│   ├── MainPage.xaml(.cs)         # Sekmeler, araç çubuğu, adres çubuğu, sağ tık, ekran görüntüsü
│   ├── AppModeWindow.xaml(.cs)    # Araç çubuksuz "uygulama modu" penceresi
│   ├── SettingsPage / DownloadsPage / ProfilePage / ExtensionsPage /
│   │   HistoryPage / BookmarksPage / AboutPage / NewTabPage   # zenit:// modal sayfaları
│   ├── AppSettings.cs            # Ayarlar (settings.json)
│   ├── SessionState.cs           # Sekme oturumu
│   ├── HistoryStore.cs / BookmarkStore.cs / DownloadStore.cs / InstalledAppsStore.cs
│   ├── ExtensionService.cs       # Userscript eklenti sistemi + runtime
│   ├── ExtensionStoreService.cs  # Eklenti Mağazası kataloğu/kurulumu
│   ├── AppearanceService.cs      # Görünüm: açık tonlar + vurgu renkleri
│   ├── PrivacyService.cs         # İzleyici engelleme / betik ayarı
│   ├── UpdateService.cs          # GitHub Releases tabanlı güncelleme
│   ├── Storage.cs                # Atomik JSON yazımı
│   ├── InternalUi.cs             # Dahili sayfaların ortak parçaları
│   ├── TabEntry.cs               # Sekme modeli
│   ├── Extensions/               # Yerleşik eklentiler
│   └── Assets/                   # Uygulama ikonu
├── store/                         # Eklenti Mağazası kataloğu ve eklenti betikleri
├── README.md
└── LICENSE                        # MIT
```

## Lisans

MIT — detaylar [`LICENSE`](LICENSE) dosyasındadır.
