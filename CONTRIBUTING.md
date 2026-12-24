# Katkı Rehberi

Zenit'e katkıda bulunmak istediğin için teşekkürler! Bu rehber; projeyi nasıl derleyeceğini, kod standartlarını ve eklenti geliştirmeyi anlatır.

## Başlarken

### Gereksinimler

- Windows 10 (1809+) veya Windows 11
- .NET 8 SDK
- Visual Studio 2022 ("Windows uygulama geliştirme" iş yükü) **veya** msbuild
- Inno Setup 6 (kurulum paketi oluşturmak istersen, isteğe bağlı)

### Derleme

```bash
git clone https://github.com/Lionapp1/Zenit.git
cd Zenit

# x64 taşınabilir sürüm
dotnet publish src/Zenit/Zenit.csproj -c Release -r win-x64 --self-contained true \
  -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -o publish

# ARM64 taşınabilir sürüm (Windows ARM cihazlar için)
dotnet publish src/Zenit/Zenit.csproj -c Release -r win-arm64 --self-contained true \
  -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None -o publish-arm64

# Kurulum paketi (Inno Setup kuruluysa)
ISCC.exe /DMyAppVersion=1.0.0 installer\Zenit.iss
```

Visual Studio ile açıp F5'e basarak da doğrudan çalıştırabilirsin. Proje yapısı ve özellik listesi için [README.tr.md](README.tr.md) dosyasına bak.

## Kod standartları

- Dil: **C#** (Nullable açık, güncel dil özellikleri serbest). Arayüz: **WinUI 3 + WebView2**.
- Var olan stili koru: alanlar `_camelCase`, metotlar/properties `PascalCase`, `using` sıralaması mevcut dosyalardaki gibi.
- Açıklamalar ve XML dokümantasyon yorumları **Türkçe ve kısa** yazılır.
- UI iş parçacığı çökmesini önlemek için kritik olmayan yerlerde `try/catch` ile sessizce geçme deseni kullanılır; aynen koru. Gerçek hataları yutma — kullanıcıya bildirmesi gereken durumda göster.
- **Performans kuralı (önemli):** Sayfaya enjekte edilen betikler hafif olmalı. Tam sayfa taraması yapma; yalnızca yeni eklenen öğeleri küçük partiler hâlinde işle, zamanlayıcı/debounce kullan, kapatıldığında her şeyi temizle (`window.__zenit.onDisable`).

## Eklenti geliştirme

İki eklenti yolu vardır:

### 1) Yerleşik eklenti

`src/Zenit/Extensions/<kimlik>/` klasörüne iki dosya ekle:

```json
// manifest.json
{
  "name": "Eklenti Adı",
  "description": "Kısa açıklama",
  "version": "1.0.0",
  "script": "content.js"
}
```

```js
// content.js — standart userscript (IIFE)
(function () {
  'use strict';

  if (window.top !== window) {
    return;
  }

  var timer = setInterval(doWork, 1000);
  var observer = new MutationObserver(onDomChange);

  if (window.__zenit) {
    // Kapatılınca her şey temizlenmeli: zamanlayıcılar, observer'lar, dinleyiciler
    window.__zenit.onDisable(function () {
      clearInterval(timer);
      observer.disconnect();
    });
  }
})();
```

Yerleşik eklentiler varsayılan açık gelir; `zenit://extensions` sayfasından kapatılabilir.

### 2) Eklenti Mağazası eklentisi

- Betiği `store/extensions/<kimlik>.js` olarak ekle.
- `store/catalog.json` içine kaydını ekle (`id`, `name`, `description`, `author`, `version`, `category`, `script`).
- Mağaza eklentileri kullanıcı makinesinde `%LOCALAPPDATA%\Zenit\Extensions\<kimlik>\` altına kurulur.

## Sürümleme

- Sürüm numarasını **elle değiştirme**: CI, `vX.Y.Z` etiketini alıp derlemeye `/p:Version` olarak verir.
- `main` dalına push CI'yı çalıştırır; `v*` etiketi push edildiğinde GitHub Release (kurulum + taşınabilir paketler) otomatik oluşur.
- Commit mesajları Türkçe, kısa ve emir kipinde yazılır (örn. `Sekme sabitleme ekle`).

## Pull Request süreci

1. Depoyu forkla, konu için bir dal aç (`feat/...`, `fix/...` önekleri önerilir).
2. Değişikliğini yap; Windows'ta derlemenin başarılı olduğunu doğrula.
3. PR açıklamasında neyi değiştirdiğini ve nasıl test ettiğini yaz (hangi sayfada denedin vb.).
4. CI yeşil olmalı; doküman etkisi varsa README'yi (TR + EN) güncellemeyi unutma.

## Hata bildirimi

Lütfen repo'daki **hata bildirimi** şablonunu kullan: sorun açıklaması, yeniden üretme adımları, Zenit ve Windows sürümü. Ekran görüntüsü çok yardımcı olur.
