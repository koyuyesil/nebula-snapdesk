# Nebula SnapDesk

**Ofis işleri için fotoğraf düzenleyici, pano ve ekran alıntısı**

[English](README.md) · **Türkçe**

Windows için çerçevesiz görünümlü, hafif bir resim görüntüleyici ve düzenleyici. Birçok belge fotoğrafını sekmelerde açın, hepsini birden düzleştirip beyazlatın ve tek seferde kaydedin.

| Köşeler her sekmede bulunur | Kaydetmeden önce sonucun önizlemesi |
| --- | --- |
| ![Sekmelerde dört belge fotoğrafı, ilkinin köşeleri işaretli](docs/images/tr-corners.png) | ![Aynı sayfa A4 oranında düzleştirilmiş ve beyazlatılmış, açık tema](docs/images/tr-preview.png) |

## Birçok resmi birlikte düzenleme

1. **Açın:** Birden çok resmi seçin, sürükleyin ya da yapıştırın. Her biri kendi sekmesinde açılır.
2. **Ayarları seçin:** Alttaki çubukta en-boy oranı, yön, boyut, **Perspektif** ve **Beyazlat** bulunur. Tüm sekmelere ya da yalnızca bu sekmeye uygulanır.
3. **⚠ işaretli sekmeleri kontrol edin:** Bunların köşelerinden emin olunamamıştır. Köşeleri sürükleyin, Enter ile onaylayıp sonrakine geçin.
4. **Tümünü kaydet** değişen sekmelerin hepsini yazar.

<img src="docs/images/tr-save.png" alt="Tümünü kaydet seçenekleri: konum, dosya adı, biçim, üzerine yazma" width="420">

- Ayarlar kaydedene kadar resme işlenmez; oranı ya da bir köşeyi istediğiniz an değiştirebilirsiniz. **Önizle** sonucu gösterir.
- Elle taşıdığınız köşeler, tüm sekmelerin ayarı değişse de korunur.
- Özgün dosyalara varsayılan olarak dokunulmaz, yanlarına yeni dosyalar yazılır (`fatura_duzenlenmis.jpg`). Üzerine yazmak onay ister.
- Kaç resim açık olursa olsun bellek kullanımı sınırlı kalır: son zamanlarda kullanılmayan resimler bırakılır, gerekince yeniden üretilir.

## Özellikler

- **Perspektif düzeltme**: Eğik çekilmiş sayfayı taranmış gibi düzleştirir.
- **Belge iyileştirme**: Gölgeleri ve sarı tonu giderir, kağıdı beyazlatır, yazıyı koyulaştırır; renkli mürekkebi, başlık bantlarını ve resimleri korur.
- Sabit oranlı **kırpma** (1:1, 4:3, 3:2, 16:9, A4), piksel ya da yüzdeyle **boyutlandırma**, **döndürme** ve **çevirme**.
- **İşaretleme**: Kalem, vurgulayıcı ve silgi; 6 renk, 3 kalınlık. Düz çizgi için Shift basılı tutulur.
- **Ekran alıntısı**: Serbest biçim, dikdörtgen, pencere ya da tam ekran; Ctrl+PrtSc ile her yerden. Panoya kopyalanır ve düzenleyicide açılır.
- **Sistem tepsisi**: Kapatınca çalışmayı sürdürür (ayarlardan kapatılabilir). Simgeye tıklayınca ekran alıntısı alınır, sağ tık menüyü açar.
- **Görünüm**: Açık, koyu ya da sistem teması; buzlu cam, şeffaf, opak ya da siyah çerçeve.
- **Dil**: İngilizce ve Türkçe; ayarlardan yeniden başlatmadan değişir.
- PNG, JPEG, BMP, GIF, TIFF, ICO ve WebP açar. Resim başına 30 adıma kadar geri alınır.

**Bilmenizde yarar var:** Tarih ve konum gibi fotoğraf bilgileri (EXIF) kaydedilen dosyalara yazılmaz. Çok sayfalı TIFF'in yalnızca ilk sayfası, hareketli GIF'in yalnızca ilk karesi açılır; Tümünü kaydet bunların üzerine asla yazmaz.

## Kısayollar

Uygulamada **F1** ile de görebilirsiniz.

| Tuş | İşlev |
| --- | --- |
| Ctrl+O · resme çift tık | Resim aç |
| Ctrl+S / Ctrl+Shift+S | Farklı kaydet / tümünü kaydet |
| Ctrl+C / Ctrl+V | Kopyala / yapıştır |
| Ctrl+Z / Ctrl+Y | Geri al / yinele |
| Ctrl+Tab / Ctrl+Shift+Tab | Sonraki / önceki sekme |
| Ctrl+W · sekmeye orta tık | Sekmeyi / resmi kapat |
| Ctrl+Shift+W | Tüm sekmeleri kapat |
| ← / → | Önceki / sonraki sekme; tek resimde klasördeki önceki / sonraki resim |
| Enter | Uygula; Perspektif açıkken köşeleri onayla ve sonraki ⚠ sekmeye geç |
| Esc | İptal |
| C · P · M · B · E | Kırp · perspektif · işaretle · boyutlandır · iyileştir |
| L / R · H | Sola / sağa döndür · çevir |
| Ctrl + L / R / H ya da düğmeye Ctrl+tık | Tüm sekmeleri döndür / çevir |
| K · V · S, 1 · 2 · 3 (işaretlemede) | Kalem · vurgulayıcı · silgi, çizgi kalınlığı |
| Ctrl+N / Ctrl+PrtSc | Yeni ekran alıntısı / her yerden ekran alıntısı |
| 1 · 2 · 3 · 4 (alıntıda) | Serbest · dikdörtgen · pencere · tam ekran |
| Fare tekerleği · + / − | Yakınlaştır / uzaklaştır |
| Sürükle · orta tuş | Kaydır |
| F · Ctrl+0 / Ctrl+1 | Sığdır / %100 |
| F11 · çerçeveye çift tık | Tam ekran |

## Derleme

Windows ve .NET 10 SDK ya da üstü gerekir.

```
dotnet run --project NebulaSnapDesk
dotnet test
```

Ayarlar `%AppData%\NebulaSnapDesk\settings.json` dosyasında saklanır. Eski Nebula Simple Photo Editor ayarları ilk açılışta kopyalanır. Nebula uygulamalarının ortak görünümü [docs/DESIGN.md](docs/DESIGN.md) dosyasındadır. Yeni dil eklemek için `Localization/Strings.resx` dosyasını `Strings.<kod>.resx` adıyla çevirin; kodu `Loc.Languages` listesine, düğmesini `MainWindow.xaml` içindeki ayarlara ekleyin.
