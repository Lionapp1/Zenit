# Zenit

![Zenit](docs/banner.svg)

**Hızlı, sade ve modern Windows masaüstü tarayıcısı.** WinUI 3 arayüzü + WebView2 (Chromium) motoru.

[![Sürüm](https://img.shields.io/github/v/release/Lionapp1/Zenit?label=s%C3%BCr%C3%BCm&color=2B7FFF)](https://github.com/Lionapp1/Zenit/releases)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D4)
![.NET](https://img.shields.io/badge/.NET-8-512BD4)
![Arayüz](https://img.shields.io/badge/UI-WinUI%203-2B7FFF)
![Lisans](https://img.shields.io/badge/license-MIT-green)

---

## Ekran görüntüleri

| Ana pencere | Ayarlar | Eklentiler |
| --- | --- | --- |
| ![Zenit ana pencere](docs/screenshots/01-main-window.svg) | ![Zenit ayarlar](docs/screenshots/02-settings.svg) | ![Zenit eklentiler](docs/screenshots/03-extensions.svg) |

## Öne çıkanlar

| Alan | Neler var |
| --- | --- |
| **Gezinme** | Çoklu sekme (her sekme kendi WebView2'si), sürükle-bırak sıralama, `Ctrl+T/W/L/R` kısayolları, sekme sağ tık menüsü (yenile, çoğalt, adresi kopyala, kapat, diğerlerini/sağdakileri kapat), oturum kalıcılığı |
| **Sekmeler ve üst alan** | Cam zemin üzerinde beyaz aktif sekme, gerçek favicon/yükleme durumu, yüklenirken ince ilerleme çizgisi ve “Durdur” düğmesi, sekme çubuğunun boş alanına çift tıkla yeni sekme, sekmeye orta tıkla kapat, sekme sabitleme (pin: sabit sekmeler en solda kalır, kapatılamaz, oturumda geri gelir) |
| **Akıllı adres çubuğu (Omnibox)** | Geçmiş, favoriler ve yerleşik aramadan öneriler; URL/arama otomatik ayrımı; sade URL gösterimi, odakta tam URL, uzun URL kısaltma, kilit ve favori ikonu |
| **Gizlilik ve güvenlik** | Gelişmiş izleme koruması (Kapalı/Temel/Dengeli/Sıkı), üçüncü taraf çerez kısıtlama, Do Not Track + GPC sinyali, JavaScript engelleme, site izinleri yönetimi (kamera/mikrofon/konum/bildirim), seçmeli veri temizliği |
| **Araçlar** | Bağlama duyarlı sağ tık menüsü, seçili yabancı metni **Türkçeye çevir ve kopyala**, sekme sağ tık menüsü, bölge seçerek ekran görüntüsü, resmi panoya kopyalama, indirme bildirimleri, geçmiş, favoriler, “uygulama olarak yükle/kaldır”, varsayılan tarayıcı yapma |
| **Parolalar ve otomatik doldurma** | Yerel parola yöneticisi (Windows DPAPI ile korumalı), oturum açma bilgilerini kaydetme/doldurma, kayıtlı parolaları görüntüleme/silme, form otomatik doldurma |
| **Kararlılık** | Sayfa açılamazsa anlaşılır Türkçe hata ekranı (sunucu bulunamadı, bağlantı yok, zaman aşımı, sertifika…) ve tek tıkla **Tekrar dene** / **Ana sayfa**. Dosya indirmeleri (GitHub release vb.) hata ekranı göstermez; sayfa olduğu gibi kalır |
| **Eklentiler** | Zenit userscript sistemi + **Chrome eklentileri (WebView2)** + **Eklenti Mağazası**; 9 yerleşik eklenti, anında aç/kapat |
| **Görünüm** | Her zaman aydınlık: 4 ışık tonu (Berrak, Buz, Kum, Adaçayı), 4 vurgu rengi, buzlu cam üst bar, kompakt yerleşim |
| **Performans** | WebView2 ortamı açılışta önceden hazırlanır, sekmeler tembel başlatılır, arka plan sekmeleri kısa gecikmeyle askıya alınır, eklentiler yalnızca yeni öğeleri toplu işler (ağır tarama yok), medya indirmeleri diske akışla yazılır |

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
| X Sade Mod | X’te sponsorlu gönderileri ve Premium/Grok/Doğrulama tanıtımlarını gizler (Neler Oluyor ve Kimi Takip Etmeli kalır) |
| Instagram Medya İndirici | Instagram’da görsel veya videoların üzerine gelince **Görseli indir / Videoyu indir** düğmesi gösterir; en yüksek çözünürlüklü görseli ve videoyu çerezlerle birlikte diske indirir |

Eklentiler `zenit://extensions` sayfasından yönetilir; değişiklik açık sayfalara anında uygulanır.

### Eklenti Mağazası

`Eklentiler` sayfasındaki **Eklenti Mağazası**, GitHub deposundaki [`store/catalog.json`](store/catalog.json) kataloğunu okur. Tek tıkla yüklenen eklentiler `%LOCALAPPDATA%\Zenit\Extensions` altına kurulur; kaldırınca hem dosyaları silinir hem açık sayfalardaki etkisi temizlenir. Katalog şu anda 4 seçilmiş eklenti içerir: Gece Okuyucu, Element Gizle, Görsel Büyütücü ve Okunaklı Metin.

### Chrome eklentileri

WebView2'nin yerel Chrome eklentisi desteği açıktır (`AreBrowserExtensionsEnabled`). Eklentiler sayfasından **Klasörden yükle** ile `manifest.json` içeren bir Chrome eklentisi klasörü (unpacked) seçilir; eklenti profil üzerinde kalıcı olarak yüklenir, aç/kapat ve kaldır işlemleri aynı sayfadan yapılır. **Chrome Web Store'u aç** düğmesi mağazayı yeni sekmede açar. Chrome eklentileri tüm sekmelerde ve uygulama modu penceresinde çalışır.

### Görünüm

`Ayarlar → Görüm` bölümünde her zaman aydınlık tema üzerinde 4 seçenek bulunur ve değişiklikler anında uygulanır:

- **Işık teması:** Berrak, Buz, Kum, Adaçayı
- **Vurgu rengi:** Mavi, Mor, Yeşil, Turuncu
- **Buzlu cam üst bar:** akrilik efekti aç/kapat
- **Kompakt yerleşim:** daha ince araç çubuğu ve adres çubuğu

## Sağ tık menüsü

Bağlama göre değişir: bağlantı, resim/video/ses, seçili metin ve yazı alanı için doğru seçenekler. WebView2 bir bağlantı/medya bildirmezse sayfada imlecin altındaki öğe algılanır; sağ tıkı engelleyen sitelerde de çalışır.

Seçili yabancı metinde **Türkçeye çevir ve kopyala** seçeneği metni doğrudan Türkçeye çevirir, sonucu panoya kopyalar ve kısa bildirimle kaynak dili gösterir; metin zaten Türkçeyse olduğu gibi kopyalar. **Google Çeviri’de aç** seçeneği çeviriyi yeni sekmede açar.

Medya indirme iki aşamalıdır: sayfa içi `fetch` + blob; CORS engellerse WebView2 çerezleri ve referer ile ana uygulama dosyayı diske akış olarak indirir. Görseller ayrıca doğrudan panoya kopyalanabilir.

### Instagram medya indirme

Yerleşik **Instagram Medya İndirici** eklentisi `instagram.com` üzerinde çalışır. Görsel veya videonun üzerine gelindiğinde sağ üstte beliren düğmeyle:

- **Görseller:** `srcset` içindeki en büyük aday seçilir, dosya adı gönderi koduna göre oluşturulur (`instagram-gorsel-<kod>.jpg`).
- **Videolar:** Akış (MSE) `blob:` adresi kullanılsa bile ağdan geçen `.mp4` istekleri ve `performance` kayıtları izlenerek gerçek video adresi bulunur (`instagram-video-<kod>.mp4`).
- İndirme işini ana uygulama WebView2 çerezleri ve Instagram referer’ıyla yapar; ilerleme İndirmeler sayfasında canlı görünür, iptal/hata durumunda geçici dosya temizlenir.

Eklenti diğer sitelerde hiç çalışmaz; kapatıldığında düğmesi, olay dinleyicileri ve ağ kancaları anında temizlenir.

## Kurulum

[Releases](https://github.com/Lionapp1/Zenit/releases) sayfasından:

- **`Zenit-Setup.exe`** → kurulum (yönetici izni gerekmez, kullanıcı bazlı)
- **`Zenit-win-x64.zip`** → kurulum istemeyen taşınabilir sürüm (`Zenit.exe`)
- **`Zenit-win-arm64.zip`** → ARM64 Windows cihazları için taşınabilir sürüm

Kurulum yeri: `%LOCALAPPDATA%\Programs\Zenit` · Kısayollar: Başlat menüsü (isteğe bağlı masaüstü)

> Kurulum paketi kod imzalı olmadığından Windows SmartScreen “Bilinmeyen yayıncı” uyarısı gösterebilir; **Yine de çalıştır** ile devam edilir.

Veriler: `%LOCALAPPDATA%\Zenit\` (WebView2 profili, `settings.json`, `session.json`, `history.json`, `bookmarks.json`, `downloads.json`, `apps.json`, `Extensions`).

**Kaldırma:** Windows Ayarlar → Uygulamalar → Zenit (veya kurulum klasöründeki `unins000.exe`).

## Geliştirme

Gereksinimler: Windows 10 (1809+) / Windows 11, .NET 8 SDK, Visual Studio 2022 (“Windows uygulama geliştirme” iş yükü) veya msbuild, Inno Setup 6 (kurulum paketi oluşturmak için).

**Katkı rehberi:** [`CONTRIBUTING.md`](CONTRIBUTING.md) (derleme, kod standartları ve eklenti geliştirme).

```bash
git clone https://github.com/Lionapp1/Zenit.git
cd Zenit

dotnet publish src/Zenit/Zenit.csproj -c Release -r win-x64 --self-contained true \
  -p:WindowsAppSDKsSelfContained=true -p:WindowsPackageType=None -o publish

# ARM64 (Windows ARM cihazlar)
dotnet publish src/Zenit/Zenit.csproj -c Release -r win-arm64 --self-contained true \
  -p:WindowsAppSDKsSelfContained=true -p:WindowsPackageType=None -o publish-arm64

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

`main` dalına push CI’yı çalıştırır; `v*` etiketi (ör. `v2.13.0`) push edildiğinde GitHub Release otomatik oluşturulur:

```bash
git tag v2.19.0 && git push origin v2.19.0
```

## Proje yapısı

```
Zenit/
├── .github/workflows/release.yml   # CI: derleme + kurulum paketi + release
├── docs/banner.svg                # README görseli
├── installer/Zenit.iss            # Inno Setup tanımı
├── src/Zenit/
│   ├── App.xaml(.cs)              # Uygulama girişi, uygulama modu
│   ├── MainWindow.xaml(.cs)       # Ana pencere
│   ├── MainPage.xaml(.cs)         # Sekmeler, araç çubuğu, adres çubuğu, sağ tık, ekran görüntüsü
│   ├── AppModeWindow.xaml(.cs)    # Araç çubuksuz "uygulama modu" penceresi
│   ├── SettingsPage / DownloadsPage / ProfilePage / ExtensionsPage /
│   │   HistoryPage / BookmarksPage / AboutPage / NewTabPage   # zenit:// modal sayfaları
│   ├── AppSettings.cs            # Ayarlar (settings.json)
│   ├── SessionState.cs          # Sekme oturumu
│   ├── HistoryStore.cs / BookmarkStore.cs / DownloadStore.cs / InstalledAppsStore.cs
│   ├── ExtensionService.cs       # Userscript eklenti sistemi + runtime
│   ├── ExtensionStoreService.cs  # Eklenti Mağazası kataloğu/kurulumu
│   ├── AppearanceService.cs      # Görünüm: açık tonlar + vurgu renkleri
│   ├── TranslationService.cs     # Seçili metni Türkçeye çevirme + kopyalama
│   ├── PrivacyService.cs         # İzleyici engelleme / betik ayarı
│   ├── UpdateService.cs          # GitHub Releases tabanlı güncelleme
│   ├── Storage.cs                # Atomik JSON yazımı
│   ├── InternalUi.cs             # Dahili sayfaların ortak parçaları
│   ├── TabEntry.cs               # Sekme modeli
│   ├── Extensions/               # Yerleşik eklentiler
│   └── Assets/                   # Uygulama ikonu
├── store/                         # Eklenti Mağazası kataloğu ve eklenti betikleri
├── README.md
├── README.tr.md                  # Türkçe README çevirisi
├── CONTRIBUTING.md               # Katkı rehberi
└── LICENSE                        # MIT
```

## Lisans

MIT — detaylar [`LICENSE`](LICENSE) dosyasındadır.
