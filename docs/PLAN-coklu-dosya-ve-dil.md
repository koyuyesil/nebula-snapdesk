# Plan: Sekmeli toplu düzenleme ve çoklu dil

Tarih: 2026-12-30 · Durum: tüm adımlar (0-6) tamamlandı

- **Bölüm A:** Birden çok resmi sekmelerde açma, ortak ayarı hepsine uygulama, tek tek düzeltme, tümünü kaydetme
- **Bölüm B:** Çoklu dil: varsayılan İngilizce, Türkçe desteği
- **Bölüm C:** Birleşik uygulama sırası
- **Bölüm D:** .NET 10 geçişi

---

## A. Sekmeli toplu düzenleme

### A1. Kullanıcı akışı

1. Kullanıcı birden çok resim seçer, sürükler ya da yapıştırır. Her resim bir sekmede açılır.
2. Alttaki toplu işlem çubuğunda en-boy oranını (ör. A4), **Perspektif** ve **Beyazlat** seçeneklerini belirler.
   Ayar tüm sekmelere uygulanır, köşeler her resimde otomatik bulunur.
3. Sekmeleri gezer, gerekiyorsa köşeleri sürükler. Köşesi bulunamayan sekmeler ⚠ ile işaretlidir.
4. **Tümünü kaydet** kırpma, perspektif ve beyazlatmayı tam çözünürlükte uygular ve dosyaları yazar.

### A2. Temel karar: ayarlar kaydedene kadar resme işlenmez

Bugün her işlem pikselleri hemen değiştiriyor (`ApplyEdit`). Toplu akışta bu işe yaramaz: perspektif bir kez
uygulanınca köşeler artık düzeltilemez. Bu yüzden her sekme, resmin yanında küçük bir **tarif** taşır:

```csharp
internal sealed record EditRecipe
{
    public AspectChoice Aspect { get; init; }        // Free, 1:1, 4:3, 3:2, 16:9, A4
    public Orientation Orientation { get; init; }    // Auto, Portrait, Landscape
    public bool Perspective { get; init; }
    public bool Whiten { get; init; }
    public Quad? Corners { get; init; }              // resim pikseli: TL, TR, BR, BL
    public CornerSource CornerSource { get; init; }  // None, Detected, Uncertain, User
    public Rect? Crop { get; init; }                 // yalnızca perspektif kapalıyken
}

internal sealed record DocumentState(BitmapSource? Pixels, EditRecipe Recipe);
```

Kazanımları:

- Köşeler ve oran kaydetmeden önce istenildiği kadar değiştirilebilir, kalite kaybı olmaz.
- Geri al, tarif değişikliklerini de kapsar.
- Pikseli değişmemiş sekmenin resmi bellekten atılıp gerektiğinde dosyadan yeniden yüklenebilir.

### A3. İşlem kuralları

| Durum | Sonuç |
| --- | --- |
| Perspektif açık, köşe var | Dörtgen düzleştirilir ve çıktı **seçilen orana** getirilir. A4 seçiliyse sonuç tam A4 oranında olur, ek kırpma yapılmaz |
| Perspektif açık, oran Serbest | Bugünkü davranış: boyut köşe uzaklıklarından hesaplanır |
| Perspektif açık, köşe yok | Oran ortadan kırpılır, sekme ⚠ alır |
| Perspektif kapalı | Seçilen orana göre ortalanmış kırpma; sekmede taşınabilir |
| Yön: Auto | Dörtgen ya da resim dikeyse dikey, yataysa yatay |
| Beyazlat | **Geometriden sonra** çalışır; masa ve arka plan kağıt rengi tahminini bozmaz |

- **Elle düzeltilen köşeler korunur.** Toplu ayar değişince yalnızca `Detected` ve `Uncertain` köşeler yenilenir.
- **Kapsam seçimi:** Çubukta `Tüm sekmeler / Bu sekme`. "Bu sekme" ile verilen ayar o sekmeye özel olur.
- **Tekil araçlarla ilişki:** Döndür ve çevir, köşeleri de birlikte dönüştürür. İşaretleme, yeniden boyutlandırma ve
  serbest kırpma, tarifi önce resme işler (geri alınabilir). Aksi halde beyazlatma, çizilen vurgulayıcıyı silebilir.

### A4. Arayüz

```
┌──────────────────────────────────────────────────────────────────────┐
│ Nebula                                             [?][⚙] | [–][□][×] │
│ [▣ fatura1 •  ×][▣ fatura2 ⚠ ×][▣ fatura3 ×]                  [+][▾] │ ← sekme şeridi
│ ┌──┐ ┌────────────────────────────────────────────────────────┐ ┌──┐ │
│ │  │ │            resim + sürüklenebilir köşeler              │ │  │ │
│ └──┘ └────────────────────────────────────────────────────────┘ └──┘ │
│ [Tümü|Bu sekme] | Oran: A4 ▾ [↻] | [Perspektif][Beyazlat] | [Önizle] [Tümünü kaydet 3] │
└──────────────────────────────────────────────────────────────────────┘
```

**Sekme şeridi**
- Yalnızca 2 veya daha çok resimde görünür; tek resimde uygulama bugünkü gibi kalır.
- Sekmede küçük resim, ad, • (kaydedilmemiş), ⚠ (köşe kontrolü gerekli) ve × bulunur. Tam yol ToolTip'te yazar.
- Sığmazsa tekerlekle yatay kayar; `▾` tüm sekmeleri listeler. Renkler mevcut tema kaynaklarından gelir.

**Toplu işlem çubuğu**
- 2+ sekmede, tekil bir mod açık değilken `infoPill` yerine görünür. Dosya bilgisi sahnenin köşesine taşınır.
- Oran, yer kazanmak için 7 düğme yerine açılır liste olur. **Önizle**, etkin sekmenin sonucunu arka planda üretir.

**Pencere boyutu (önemli)**
- Pencere şu an her resmin boyutuna uyuyor. Sekme değiştikçe pencere sıçrar ve sekmeler imlecin altından kaçar.
- 2+ sekmede sahne boyutu sabit kalır, resim içine sığdırılır, zoom pencereyi büyütmez.
- `TopBarHeight` kullanan hesaplar (`StageSize`, `StageOrigin`, `MaxStageSize`, `SizeWindow`, `PlaceStage`)
  şerit yüksekliğini de sayan tek bir `TopInset` özelliğine geçer.

**Kısayollar**

| Tuş | İşlev |
| --- | --- |
| Ctrl+Tab / Ctrl+Shift+Tab | Sonraki / önceki sekme |
| ← / → | 2+ sekmede sekme değiştirir; tek resimde klasörde gezinir (bugünkü gibi) |
| Ctrl+W, orta tık | Sekmeyi kapat |
| Ctrl+Shift+S | Tümünü kaydet |
| Enter | Köşeleri onayla (⚠ kalkar), sonraki ⚠ sekmeye geç |

`Key.S when ctrl` bugün Ctrl+Shift+S'yi de yakalıyor; yeni durum ondan önce yazılmalı.

**Açma davranışı**
- Aç, bırak, yapıştır ve komut satırı çoklu dosya alır. Bugün bırakma ve yapıştırma yalnızca ilk dosyayı açıyor.
- Yeni resimler ve ekran alıntıları yeni sekmede açılır; "değişiklikler kaybolacak" sorusu yalnızca kapatırken kalır.
- Zaten açık olan dosya yeniden açılmaz, sekmesine geçilir. Açılamayanlar sonda tek listede bildirilir.

### A5. Tümünü kaydet

Küçük bir panel açılır, seçimler hatırlanır:

- **Konum:** aynı klasör (varsayılan) ya da seçilen klasör
- **Ad:** `{ad}_edited` (varsayılan son ek; değiştirilebilir). Ad doluysa `(2)`, `(3)`… eklenir
- **Biçim:** aynısı (varsayılan), JPEG ya da PNG
- **Özgün dosyaların üzerine yaz:** kapalı gelir, açılırsa onay istenir

Kurallar:

- Köşesi onaylanmamış sekme varsa sorulur: *Kontrol et / Yine de kaydet*.
- İlerleme "4 / 12" olarak görünür ve iptal edilebilir. Bir dosyadaki hata diğerlerini durdurmaz; sonda özet verilir.
- Kaydedilen sekmenin tarifi korunur; köşe düzeltilip yeniden kaydedilebilir.
- "Aynısı" seçiliyken `.webp` ve `.ico` PNG'ye çevrilir. `ImageProcessor.Save` bugün bu uzantılara PNG içeriği yazar,
  yani uzantı ile içerik uyuşmaz.
- Çok sayfalı TIFF ve hareketli GIF'in yalnızca ilk karesi yükleniyor. Bunlarda üzerine yazma engellenir.
- Üzerine yazma geçici dosya ve `File.Replace` ile yapılır. EXIF bilgisi korunmaz; onay metninde belirtilir.

### A6. Bellek ve hız

12 MP bir resim bellekte yaklaşık 48 MB tutar; 20 resim yaklaşık 1 GB eder. Bu yüzden:

- Açık pikseller 512 MB'lık ortak bütçeyi paylaşır (`PixelSource.cs`): sekmeler, komşular ve geri alma geçmişi. Sınır aşılınca
  en uzun süredir kullanılmayanlar bırakılır, gerekince kayıpsız olarak yeniden üretilir.
- Dosyanın sıkıştırılmış hali bellekte kalır. Böylece dosya silinse, değişse ya da üzerine yazılsa da özgün resme dönülebilir;
  ayrı bir uyarıya gerek kalmaz.
- Döndürme ve çevirme tembeldir; pikseller, sekme açılınca ya da kaydedilince hesaplanır.
- Köşe algılama ve kaydetme arka planda, en çok 2 resim aynı anda çalışır. İşlemler kendi içinde zaten paraleldir.

### A7. Kod değişiklikleri

| Dosya | Değişiklik |
| --- | --- |
| `ImageDocument.cs` (yeni) | Yol, ad, `DocumentState`, geri al / yinele, kaydedilmiş durum, küçük resim, zoom ve kaydırma |
| `EditRecipe.cs` (yeni) | Tarif ve geometri hesapları (arayüzden bağımsız, test edilebilir) |
| `RecipeRenderer.cs` (yeni) | Kaynak → perspektif / kırpma → beyazlatma. Önizleme ve kayıt aynı kodu kullanır |
| `BatchSaver.cs` (yeni) | Adlandırma, sınırlı paralellik, ilerleme, iptal, hata özeti |
| `MainWindow.Tabs.cs`, `MainWindow.Batch.cs` (yeni) | Sekme şeridi ve toplu işlem çubuğu |
| `ImageProcessor.cs` | `PerspectiveCorrect` isteğe bağlı hedef oran alır; `DetectDocument` güven değeri döner |
| `MainWindow*.cs` | `current`, `undoHistory`, `currentPath` vb. alanlar (yaklaşık 135 kullanım) etkin `ImageDocument`'a taşınır |
| `App.xaml` | `TabItem` benzeri sekme stilleri |

**Algılama güveni:** `DetectDocument` parlak bölgenin uç noktalarını alıyor; bölge dörtgen olmasa da köşe dönebilir.
Bölge alanı dörtgen alanından belirgin farklıysa ya da bir köşe resim kenarına değiyorsa sonuç `Uncertain` sayılır ve sekme ⚠ alır. Eşik gerçek fotoğraflarla ayarlanır.

---

## B. Çoklu dil

### B1. Kararlar

- **Varsayılan İngilizce.** Windows dili Türkçe olsa da ilk açılış İngilizcedir. Mevcut kullanıcılar da güncellemeden
  sonra İngilizce görür; Türkçeyi bir kez seçmeleri gerekir.
- **Seçim:** Ayarlar panelinde `Language: English | Türkçe`. Seçim `settings.json` içinde `"Language": "en"` olarak saklanır.
- **Yeniden başlatmadan** değişir.
- **Teknik:** `.resx` kaynakları. Eksik çeviri kendiliğinden İngilizceye düşer, yeni dil tek dosyayla eklenir.

### B2. Yapı

```
Localization/
  Strings.resx       ← İngilizce (varsayılan)
  Strings.tr.resx    ← Türkçe (bugünkü metinler)
  Loc.cs             ← dil değiştirme, Loc.T("Key"), Loc.F("Key", args)
  TExtension.cs      ← XAML: {l:T Key}
```

```xml
<Button ToolTip="{l:T Tool_Open}" … />
```

`{l:T}`, `Loc.Instance` indeksleyicisine tek yönlü bağlanır. Dil değişince `PropertyChanged("Item[]")` tüm XAML
metinlerini yeniler. Anahtarlar alana göre adlandırılır: `Tool_`, `Batch_`, `Tab_`, `Settings_`, `Msg_`, `Toast_`,
`Help_`, `Tray_`, `Snip_`.

### B3. Kapsam

XAML'de yaklaşık 110 metin, ayrıca koddaki metinler:

| Yer | Yapılacak |
| --- | --- |
| `MainWindow.xaml`, `TrayMenu.xaml` | Metin ve ToolTip'ler `{l:T}` olur |
| `BuildHelp`, `UpdateUi`, `UpdateInfo` | `LanguageChanged` olayında yeniden çalışır |
| Kodla atanan ToolTip'ler (`btnMaximize`, köşe tutamaçları) | Aynı olayda yenilenir |
| `TrayIcon` | `NotifyIcon.Text` aynı olayda yenilenir |
| `TrayMenu`, `SnipWindow` | Her açılışta yeniden oluşuyor, ek iş gerekmez |
| `MessageBox` (9 yer) | Uygulamanın kendi temalı iletişim kutusu; `MessageBox` düğmeleri Windows dilinde kalır |
| Dosya filtreleri, `_duzenlenmis`, `resim`, "Ekran alıntısı …" | Kaynaktan gelir (`_edited`, `image`, `Screenshot …`) |

Ayrıntılar:

- **Yüzde:** Türkçe `%50`, İngilizce `50%`. Zoom, saydamlık ve boyut düğmeleri biçimlendiriciden geçer.
- **Kısaltmalar:** Boyut panelindeki `G` / `Y`, İngilizcede `W` / `H` olur.
- **Kısayol tuşları dile göre değişmez** (K, V, S, B ve tepsideki G, A, Q aynı kalır). Kas hafızası korunur.
- Windows'un kendi dosya pencereleri Windows dilinde kalır.
- `README.md` İngilizce olur, Türkçesi `README.tr.md` dosyasına taşınır.

### B4. Kontrol

Küçük bir test projesi (`NebulaSimplePhotoEditor.Tests`) şunları denetler: iki dilde anahtarlar eşit mi, `{0}` yer
tutucuları uyuşuyor mu, XAML'deki her `{l:T}` anahtarı var mı. Aynı proje tarif geometrisini ve dosya adlandırmayı da test eder.

---

## C. Uygulama sırası

Her adım derlenir, çalışır ve ayrı commit olur. Dil altyapısı önce gelir; böylece yeni arayüz metinleri baştan iki dilde yazılır.

| # | Adım | Bitti sayılması için |
| --- | --- | --- |
| 0 ✔ | .NET 10 geçişi (Bölüm D) | Uyarısız derlenir, mevcut özellikler çalışır |
| 1 ✔ | Dil altyapısı, metinlerin taşınması, dil seçimi, iletişim kutusu | Dil anında değişir; İngilizcede Türkçe metin kalmaz |
| 2 ✔ | `ImageDocument`'a geçiş (görünür değişiklik yok) | Tek resimde tüm özellikler eskisi gibi çalışır |
| 3 ✔ | Sekme şeridi, çoklu açma, sabit sahne, kapatma soruları | 20 resim açılır; sekme değişince pencere oynamaz |
| 4 ✔ | Tarif, toplu işlem çubuğu, köşe algılama, ⚠, önizleme | A4 + Perspektif + Beyazlat tüm sekmelere uygulanır; elle düzeltilen köşe korunur |
| 5 ✔ | Tümünü kaydet | Çıktı önizlemeyle aynıdır; iptal ve hata özeti çalışır; özgün dosyalar değişmez |
| 6 ✔ | Döndür, çevir ve yüzdeyle boyutlandırmayı tüm sekmelere uygulama; bellek ayarı; yardım ve README | 20 × 12 MP resimde bellek sınırlı kalır |

İlk kullanılabilir toplu düzenleme 5. adımda tamamlanır. En riskli adım 2'dir; bu yüzden davranış değişikliği içermez.

**Her adımda elle kontrol:** açık, koyu ve sistem teması; %100 ve %150 DPI; tam ekran ve pencere; iki dil.

### Kapsam dışı

- Çok sayfalı PDF çıktısı
- Açık pencereye ikinci süreçten dosya gönderme (Gezgin'den çoklu "Birlikte aç" ayrı pencereler açabilir)
- Oturumun, yani açık sekmelerin kapanıştan sonra geri yüklenmesi

---

## D. .NET 10 geçişi

.NET 8 desteği Kasım 2026'da bitti; .NET 10 uzun süreli destek (LTS) sürümüdür.

- Hedef `net10.0-windows`. Test projesi de aynı hedefi kullanır.
- WPF'e .NET 9 ile gelen `Window.ThemeMode`, projedeki `ThemeMode` enum'uyla çakışıyordu; enum `AppTheme` oldu.
  `settings.json` biçimi değişmedi. WPF'in deneysel Fluent teması kullanılmaz, uygulamanın kendi teması sürer.
- Yeni kod C# 14 ile yazılır (koleksiyon ifadeleri, birincil kurucular). Mevcut kod yalnızca dokunulan yerde güncellenir.
- Çalıştırmak için .NET 10 Desktop Runtime gerekir. Yayımlanan sürüm (`publish`) yeniden üretilmelidir.
