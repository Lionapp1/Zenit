# Tarayıcı

Windows masaüstü tarayıcı uygulaması (WinUI 3 / Windows App SDK ile C#). WebView2 (Microsoft Edge / Chromium motoru) kontrolü içinde web içeriğini gösterecek; tüm araç çubuğu (adres çubuğu, geri/ileri/yenile, ana sayfa) yerel WinUI 3 ile olur.

## Özellikler

- **WebView2 kontrolü**: Sayfa render etme, JavaScript, WebView2 event'leri.
- **Adres çubuğu**: URL yazıp Enter'a basarak gezinir; protokol otomatik eklenir ("example.com" → "https://example.com"). Sayfa değiştikçe güncel URL otomatik yazılır.
- **İkonlu araç çubuğu**: Geri, İleri, Yenile, Dur, Ana Sayfa ve adres çubuğu — sade, çerçevesiz butonlar ve Segoe Fluent ikonlarıyla.
- **Bağlama duyarlı sağ tık menüsü**: Her durumda gezinme öğeleri (Yenile/Durdur, Geri, İleri, Ana Sayfa, Sayfa Adresini Kopyala); bağlantıda bağlantıyı aç/kopyala, resim/video/seste kaynağı aç/kopyala, seçili metinde kopyala/ara, metin girişinde yapıştır.
- **WinUI 3 UI** (Mica backdrop, özelleştirilebilir başlık çubuğu) ve Inno Setup ile kurulabilir bir kurulum paketi.

## Gereksinimler

- Windows 10 (1809) veya üstü / Windows 11
- .NET 8 SDK
- Visual Studio 2022 (Özellik: "Windows uygulama geliştirme") veya VS Code + WinUI uzantısı (isteğe bağlı)
- Inno Setup 6 (workflow kurulum adımını çalıştırmak için; lokal kurulumda gerekmez)

## Kurulum

### GitHub Releases

1. Repo: <https://github.com/Lionapp1/Tarayici>
2. Releases sayfasından `Tarayici-Setup.exe` ve `Tarayici-win-x64.zip` dosyalarını indir.
3. Kurulum paketi için `Tarayici-Setup.exe` dosyasını çalıştır; ya da zip'i açıp `Tarayici.exe` ile çalıştır.

### Yerel derleme

1. Repo'yu klonla:
   ```bash
   git clone https://github.com/Lionapp1/Tarayici.git
   cd Tarayici
   ```
2. .NET 8 SDK ve Inno Setup kur.
3. .NET CLI ile yayın klasörü oluştur:
   ```bash
   dotnet publish src/Tarayici/Tarayici.csproj -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -o publish
   ```
4. `installer\Tarayici.iss` dosyasını [Inno Setup](https://jrsoftware.org/isinfo.php) ile der:
   ```
   ISCC.exe /DMyAppVersion=1.0.0 installer\Tarayici.iss
   ```

## GitHub Actions

Workflow (`.github/workflows/release.yml`):
- `main` dalında ve `v*` tag'lerinde çalışır.
- `msbuild` ile self-contained, x64 publish yapar (`publish\` klasörüne).
- `Tarayici-win-x64.zip` ve `Tarayici-Setup.exe` üretir.
- `v*` tag'lerinde GitHub Release oluşturur.

Güncellemek için yeni tag (`v1.0.1`) oluşturup push et.

## Proje Yapısı

```
Tarayici/
├── .github/workflows/release.yml
├── installer/Tarayici.iss
├── README.md
├── LICENSE                        # MIT
└── src/Tarayici/
    ├── App.xaml / App.xaml.cs
    ├── MainWindow.xaml / MainWindow.xaml.cs
    ├── MainPage.xaml / MainPage.xaml.cs   # Adres çubuğu, geri/ileri/yenile, WebView2
    ├── app.manifest
    ├── Tarayici.csproj
    └── Assets/AppIcon.ico
```

## Lisans

MIT — detaylar `LICENSE` dosyasındadır.
