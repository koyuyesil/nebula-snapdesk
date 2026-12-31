# Nebula SnapDesk

## Bu proje

Ekran alıntısı, pano ve hızlı resim düzenleme programı. WPF; tepsi simgesi için WinForms `NotifyIcon`.

- Metinler `Localization/Strings.resx` (İngilizce) ve `Strings.tr.resx` dosyalarındadır; ikisi birlikte değişir.
- README iki dildedir: `README.md` ve `README.tr.md` birlikte güncellenir.
- Tepsi menüsünün ayrıntılı kuralı: `.claude/rules/tray-menu-style.md`.

```powershell
dotnet run --project NebulaSnapDesk
dotnet test
```

## Ortak kurallar

Buradan aşağısı bütün Nebula projelerinde aynıdır. Birinde değişirse öbürlerine de kopyalanır.

### Yeni projeye başlarken

1. Bu dosyayı ve `CLAUDE.md` dosyasını yeni depoya kopyala, yalnızca "Bu proje" bölümünü değiştir.
2. Ortak dosyaları baştan yazma. En yakın projeden al: yandaki klasörde yoksa GitHub'da `koyuyesil/<depo>`.

| Gereken | WPF: `nebula-snapdesk` | WinUI 3: `nebula-fast-video-encoder` | MAUI: `nebula-qr-clipboard` |
|---|---|---|---|
| Proje klasörü | `NebulaSnapDesk` | `NebulaFastVideoEncoder` | `src/NebulaQr.App/Platforms/Windows` |
| Sürüm, başlık, ClickOnce ayarı | `Directory.Build.targets` (depo kökü, aynen) | aynı dosya | aynı dosya |
| Yüklü uygulamalar simgesi | `ClickOnceEntry.cs` (aynen) | aynı dosya | aynı dosya |
| Veri klasörü | `DataFolder.cs` (aynen) | `DataFolder.cs` (Core projesi) | aynı dosya |
| Tepsi simgesi ve menüsü | `TrayIcon.cs`, `TrayMenu.xaml` | `TrayIcon.cs`, `TrayPanel*.cs`, `TrayLook.cs` | `TrayIcon.cs`, `TrayMenu.cs`, `TrayLook.cs`, `TrayController.cs` |
| Tema | `ThemeManager.cs`, `ThemeSwitch.cs` | `ThemeSwitch.cs` | `ThemeSwitch.cs` |
| Hakkında | `AboutDialog.cs` | `MainWindow.About.cs` | `AboutDialog.cs` |
| Tek kopya çalışma | - | `App.cs` | `SingleInstance.cs` |
| Windows ile başlatma | `AutoStart.cs` | - | `TrayController.cs` |
| Dil | `Localization/` (resx) | `Loc.cs` ve `lang/*.json` (Core projesi) | - |
| setup.exe ek paketleri | gerekmez | `tools/bootstrapper` | `tools/bootstrapper` |
| ClickOnce düzeltmeleri | gerekmez | `.csproj` içindeki `ClickOnce*` hedefleri | `.csproj` ve `tools/clickonce.ps1` |

3. Ad alanını, program adını, tek kopya anahtarını ve kayıt defteri adını yeni programa göre değiştir. Kopyalanan projenin adı hiçbir yerde kalmasın.
4. Kullanılan her paketin lisans metnini `licenses/` klasörüne koy ve Hakkında penceresinde göster.

### Adlar

- Program adı `Nebula ...` biçimindedir. Depo adı küçük harf ve tireli, C# projeleri PascalCase.
- Pencere, kısayol, tepsi, Hakkında ve Yüklü uygulamalar aynı program adını gösterir.
- Firma KoyuMavi Teknoloji, site ve ClickOnce yayıncısı `aerospace.tr`.
- Ad, firma ve sürüm koda yazılmaz; `BuildInfo` sınıfından okunur. Pencere başlığı `BuildInfo.Title` olur.
- Sürüm `VersionPrefix` ve commit sayısından oluşur (`1.0.0.32`).

### Teknoloji

- En yeni LTS .NET kullanılır (şu an 10). LTS olmayan sürüme geçilmez.
- Windows App SDK kullanan bütün projelerde sürüm aynıdır (şu an 2.7.2).
- .NET ve Windows App Runtime programla dağıtılmaz (`SelfContained` ve `WindowsAppSDKSelfContained` false); eksikse `setup.exe` kurar.
- `Nullable` ve `ImplicitUsings` açıktır.
- Gereksiz paket ve soyutlama eklenmez.

### Arayüz

- Pencere ekranın ortasında açılır. Üstte başlık çubuğu, altta durum çubuğu vardır.
- Tema: Sistem, Açık, Koyu. Vurgu rengi Windows'tan gelir, renkler tema kaynaklarından alınır.
- Pencere, tepsi, exe ve kısayol aynı simgeyi kullanır. `app.ico` 16'dan 256 piksele kadar bütün boyutları içerir.
- Tepsi menüsü SnapDesk'inkinin görünümündedir. Gri Windows menüsü (`ContextMenuStrip`) kullanılmaz.
- Hakkında: simge, ad, sürüm, kısa açıklama, bağlantılar, lisanslar.
- Yeni ekran yazarken mevcut projedeki karşılığına bak ve aynı görünümü koru.

### Veri klasörleri ve kayıt defteri

| Ne | Nerede |
|---|---|
| Program dosyaları | `%LOCALAPPDATA%\Apps\2.0` (ClickOnce kurar; buraya veri yazılmaz) |
| Ayarlar ve veriler | `%LOCALAPPDATA%\Nebula\<Program>`, `DataFolder.Open` ile |
| FFmpeg | `%USERPROFILE%\.ffmpeg` |
| Geçici dosyalar | `%TEMP%\nebula-*`; iş bitince silinir |
| Windows ile başlatma | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |

- ClickOnce'ın kendi veri klasörü kullanılmaz: program kaldırılınca silinir.
- Program çalışma dizinine güvenmez; kendi dosyalarını `AppContext.BaseDirectory` ile bulur.
- Başlangıç kaydındaki yolu yalnızca ClickOnce ile kurulan kopya günceller.
- MAUI'de Windows klasörünün adı `Package.appxmanifest` içindeki `PublisherDisplayName` ve `ApplicationId` değerlerinden gelir. Şablondaki "User Name" bırakılmaz.
- Testler gerçek ayarlara dokunmaz (`NEBULA_DATA`).

### ClickOnce ve release

- Yayın profili `Properties/PublishProfiles/ClickOnceProfile.pubxml` dosyasıdır ve git'e girmez. Yeni projede aşağıdaki örnekten oluşturulur.
- `PublishDir` kısa kalır (`bin\app.publish\`). Yol 260 karakteri geçerse Visual Studio `0x80070003` hatası verir.
- `dotnet publish` ClickOnce üretmez; Visual Studio'nun MSBuild'i gerekir. MAUI projesinde Yayımla menüsü kapalıdır, `tools\clickonce.cmd` kullanılır.
- Önce commit, sonra yayın: tersi olursa sürümde `*` görünür.
- Release dosyası `bin\app.publish` klasörünün zip'idir: `<ProgramAdı>-ClickOnce.zip`. Etiket program sürümüdür (`v1.0.0.32`).
- Release notunda kurulum yazar: zip'in engelini kaldır, klasöre çıkar, `setup.exe` çalıştır.

```xml
<Project>
  <PropertyGroup>
    <PublishProtocol>ClickOnce</PublishProtocol>
    <Configuration>Release</Configuration>
    <Platform>Any CPU</Platform> <!-- WinUI: x64 -->
    <TargetFramework>net10.0-windows</TargetFramework> <!-- .csproj ile aynı -->
    <!-- WinUI ve MAUI: <RuntimeIdentifier>win-x64</RuntimeIdentifier> -->
    <SelfContained>False</SelfContained>
    <PublishSingleFile>False</PublishSingleFile>
    <PublishReadyToRun>False</PublishReadyToRun>
    <PublishDir>bin\app.publish\</PublishDir>
    <PublishUrl>bin\publish\</PublishUrl>
    <ApplicationVersion>1.0.0.*</ApplicationVersion>
    <ApplicationRevision>0</ApplicationRevision>
    <IsRevisionIncremented>True</IsRevisionIncremented>
    <GenerateManifests>true</GenerateManifests>
    <SignManifests>False</SignManifests>
    <MapFileExtensions>True</MapFileExtensions>
    <Install>True</Install>
    <InstallFrom>Disk</InstallFrom>
    <CreateDesktopShortcut>True</CreateDesktopShortcut>
    <CreateWebPageOnPublish>False</CreateWebPageOnPublish>
    <UpdateEnabled>False</UpdateEnabled>
    <BootstrapperEnabled>True</BootstrapperEnabled>
    <IsWebBootstrapper>False</IsWebBootstrapper>
  </PropertyGroup>
  <ItemGroup>
    <BootstrapperPackage Include="Microsoft.NetCore.DesktopRuntime.10.0.x64">
      <Install>True</Install>
      <ProductName>.NET Desktop Runtime 10 (x64)</ProductName>
    </BootstrapperPackage>
  </ItemGroup>
</Project>
```

### Çalışma biçimi

- Kullanıcıya Türkçe, kısa ve sade yaz.
- Program kodu değişmediyse test çalıştırma; değiştiyse ilgili testleri çalıştır.
- Commit, push ve release yalnızca kullanıcı isteyince yapılır. Ana dal `master`.
- `bin`, `obj`, yayın profili, parola ve anahtarlar git'e girmez.
- Denenmemiş bir şeye "çalışıyor" deme; neyin denenmediğini söyle.
