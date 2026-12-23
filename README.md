# Zenit

Windows masaüstü tarayıcı uygulaması (WinUI 3 / Windows App SDK ile C#). WebView2 (Microsoft Edge / Chromium motoru) kontrolü içinde web içeriğini gösterecek; tüm araç çubuğu (adres çubuğu, geri/ileri/yenile, ana sayfa) yerel WinUI 3 ile olur.

## Özellikler

- **WebView2 kontrolü**: Sayfa render etme, JavaScript, WebView2 event'leri.
- **Adres çubuğu**: URL yazıp Enter'a basarak gezinir; protokol otomatik eklenir ("example.com" → "https://example.com"). Sayfa değiştikçe güncel URL otomatik yazılır.
- **İkonlu araç çubuğu**: Geri, İleri, Yenile, Ana Sayfa ve adres çubuğu — sade, çerçevesiz butonlar ve Segoe Fluent ikonlarıyla.
- **Adres çubuğu içi**: solda güvenlik ikonu (https’te kilit), sağda favori yıldızı (sayfayı favorilere ekler/çıkarır); gösterim her zaman sade (protokol ve son / gizlenir), odaklanınca tam URL.
- **Ekran görüntüsü**: Menüden veya sağ tık menüsünden "Ekran görüntüsü al" ile sayfanın görünümü yakalanır; fare/parmakla bölge seçilir, seçim panoya kopyalanabilir veya Downloads klasörüne PNG olarak kaydedilir (Zenit indirme listesine eklenir).
- **Geçmiş ve Favoriler**: Her sekmede ziyaret edilen sayfalar geçmişe (`%LOCALAPPDATA%\Zenit\history.json`), yıldızla işaretlenenler favorilere (`bookmarks.json`) kaydedilir. `zenit://history` ve `zenit://bookmarks` sayfalarında aranabilir, açılabilir, tek tek veya toplu silinebilir; menüde ayrıca kısayolları vardır.
- **İndirilenler**: Yalnızca Zenit içinden yapılan indirmeler listelenir (Downloads klasörü taranmaz). Liste gerçek zamanlı güncellenir (indirme başlayınca/bittiğinde), kalıcıdır (`%LOCALAPPDATA%\Zenit\downloads.json`) ve seçili dosya açılabilir, klasör açılabilir, liste temizlenebilir.
- **Profil**: Menüden "Profil" seçilirse WebView2 kullanıcı veri klasörü, profil verileri, indirilenler klasörü ve "Google hesabını yönet" kısayolu gösterilir.
- **Hata bildirimleri**: Geçersiz URL / DNS hatası gibi durumda "Sayfa Yüklensemedi" mesajı gösterilir; WebView2 başlatılamasa bilgi verilir.
- **Profil**: Menüden "Profil" seçilirse WebView2 kullanıcı veri klasörü (profil) gösterilir, "Klasörü aç" ile klasör açılır.
- **Bağlama duyarlı sağ tık menüsü**: Bağlantıda aç / yeni sekmede aç / arka planda aç / adresi kopyala; resim-video-seste aç / yeni sekmede aç / **indir** / adresi kopyala / resmi panoya kopyala; seçili metinde kopyala / ara / çevir; metin girişinde kes / kopyala / yapıştır / tümünü seç; sayfada adresi kopyala / yazdır. WebView2 medya bildirmezse imlecin altındaki resim/video/ses otomatik algılanır; sağ tıkı engelleyen sitelerde de çalışır. Medya indirme: sayfa içi fetch + blob, CORS engeli olursa WebView2 çerezleriyle ana uygulama indirir ve İndirilenler listesine ekler.
- **Menü (üç nokta)**: Ayarlar, Eklentiler, İndirilenler, Profil, Hakkında dahili sayfaları **modal pencere** olarak açılır; ayrıca Güncellemeleri Denetle ve **Uygulama Olarak Yükle**.
- **Uygulama olarak yükle**: Bir siteyi masaüstü / Başlat menüsü kısayolu olarak kurar; kısayoldan açınca site araç çubuksuz pencerede açılır (Chrome'un "uygulama olarak yükle" davranışı gibi). Aynı penceredeki "Yüklü uygulamalar" listesinden tek tıkla **kaldırılabilir** (kısayollar silinir).
- **Açık (light) tema**: Uygulama arayüzü ve web içeriği her yerde light tema ile uyumlu; üst bar macOS tarzı buzlu cam (akrilik).
- **Eklenti sistemi**: Userscript tabanlı eklentiler (`Extensions\<ad>\manifest.json` + betik). Kurulu gelenler: **YouTube Reklam Engelleyici**, **YouTube Shorts Gizle**, **Çerez Bildirimi Gizleyici**, **Metin Kopyalama Kilidini Aç**, **Yukarı Çık Butonu**, **En İyi Kalite Görsel İndir** (X/Instagram/Threads/Pinterest), **Görünmeyen Videoları Duraklat**, **X Sade Mod** (sponsorlu gönderiler, yan panel ve X Premium/dogrulama/Grok tanıtımları gizlenir); her biri Ayarlar/Eklentiler sayfasından açılıp kapatılabilir. Kullanıcı eklentileri `%LOCALAPPDATA%\Zenit\Extensions` klasörüne eklenir.
- **Sekmeler**: Çoklu sekme (her sekme kendi WebView2'si), sekme ekleme/kapatma, sürükle-bırak sıralama, CTRL+T yeni sekme / CTRL+W sekme kapatma.
- **Otomatik güncelleme**: GitHub Releases'ten yeni sürümü denetler; yenilik notlarını gösterir, kurulum paketini ilerleme çubuğuyla indirir, SHA-256 özetiyle doğrular, sessizce kurar ve uygulamayı yeniden açar. Hakkında sayfasından veya menüden manuel denetlenebilir; açılış denetimi ayarlardan kapatılabilir.
- **Bellek tasarrufu**: Arka plandaki sekmeler askıya alınır (MemoryUsageTargetLevel = Low + TrySuspend), böylece bellek ve CPU kullanımı düşer; sekmeye dönünce otomatik devam eder.
- **Gizlilik**: Reklam/izleyici alan adlarına yapılan istekler engellenebilir (varsayılan açık; yalnızca bilinen izleyici alan adları filtrelenir), JavaScript engellenebilir ve Ayarlar’dan seçmeli tarama verisi temizliği (geçmiş, çerezler, önbellek, site verileri, form verileri, indirme geçmişi) yapılabilir. Disk önbelleği 256 MB ile sınırlıdır; “Önbelleği temizle” ile hemen boşaltılabilir.
- **Oturum kalıcılığı**: Açık sekmeler kaydedilir ve yeniden açılışta geri yüklenir; girişler, çerezler ve ayarlar güncelleme sonrası da korunur.
- **Kısayollar**: CTRL+T yeni sekme, CTRL+W sekme kapat, CTRL+L adres çubuğu, CTRL+R yenile.
- **Maximize açılış**: Ana pencere tam ekran başlar.
- **Chrome uyumlu kimlik**: Edge kimliği gizlenir; Google gibi siteler "Chrome'a geç" uyarısı göstermez.
- **Ayarlar kalıcı**: `%LOCALAPPDATA%\Zenit\settings.json`.
- **WinUI 3 UI** (Mica backdrop, özelleştirilebilir başlık çubuğu) ve Inno Setup ile kurulabilir bir kurulum paketi.

## Kurulum ve Kaldırma

Chrome gibi kullanıcı bazlı kurulur, yönetici izni gerekmez:

- **Kurulum yeri:** `%LOCALAPPDATA%\Programs\Zenit` (kullanıcının kendi klasörü)
- **Kısayollar:** Başlat menüsü (ve isteğe bağlı masaüstü)
- **Veriler:** `%LOCALAPPDATA%\Zenit\WebView2` (tarayıcı verisi) ve `%LOCALAPPDATA%\Zenit\settings.json` (ayarlar)
- **Kaldırma:** Windows Ayarlar > Uygulamalar > Zenit (veya kurulum klasöründeki `unins000.exe`) → uygulama dosyaları ve WebView2 verisi silinir, yalnızca `settings.json` kalır
- **Not:** Kurulum dosyası kod imzalı olmadığından Windows SmartScreen "Bilinmeyen yayıncı" uyarısı gösterebilir; "Yine de çalıştır" ile devam edilir.

## Gereksinimler

- Windows 10 (1809) veya üstü / Windows 11
- .NET 8 SDK
- Visual Studio 2022 (Özellik: "Windows uygulama geliştirme") veya VS Code + WinUI uzantısı (isteğe bağlı)
- Inno Setup 6 (workflow kurulum adımını çalıştırmak için; lokal kurulumda gerekmez)

## Kurulum

### GitHub Releases

1. Repo: <https://github.com/Lionapp1/Zenit>
2. Releases sayfasından `Zenit-Setup.exe` ve `Zenit-win-x64.zip` dosyalarını indir.
3. Kurulum paketi için `Zenit-Setup.exe` dosyasını çalıştır; ya da zip'i açıp `Zenit.exe` ile çalıştır.

### Yerel derleme

1. Repo'yu klonla:
   ```bash
   git clone https://github.com/Lionapp1/Zenit.git
   cd Zenit
   ```
2. .NET 8 SDK ve Inno Setup kur.
3. .NET CLI ile yayın klasörü oluştur:
   ```bash
   dotnet publish src/Zenit/Zenit.csproj -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -o publish
   ```
4. `installer\Zenit.iss` dosyasını [Inno Setup](https://jrsoftware.org/isinfo.php) ile der:
   ```
   ISCC.exe /DMyAppVersion=1.0.0 installer\Zenit.iss
   ```

## GitHub Actions

Workflow (`.github/workflows/release.yml`):
- `main` dalında ve `v*` tag'lerinde çalışır.
- `msbuild` ile self-contained, x64 publish yapar (`publish\` klasörüne).
- `Zenit-win-x64.zip` ve `Zenit-Setup.exe` üretir.
- `v*` tag'lerinde GitHub Release oluşturur.

Güncellemek için yeni tag (`v1.0.1`) oluşturup push et.

## Proje Yapısı

```
Zenit/
├── .github/workflows/release.yml
├── installer/Zenit.iss
├── README.md
├── LICENSE                        # MIT
└── src/Zenit/
    ├── App.xaml / App.xaml.cs
    ├── MainWindow.xaml / MainWindow.xaml.cs
    ├── MainPage.xaml / MainPage.xaml.cs   # Araç çubuğu, adres çubuğu, menü, WebView2
    ├── AppModeWindow.xaml / AppModeWindow.xaml.cs   # Araç çubuksuz "uygulama modu" penceresi
    ├── AppSettings.cs                    # Ayarlar (settings.json)
    ├── UpdateService.cs                  # GitHub Releases tabanlı güncelleme
    ├── app.manifest
    ├── Zenit.csproj
    └── Assets/AppIcon.ico
```

## Lisans

MIT — detaylar `LICENSE` dosyasındadır.
