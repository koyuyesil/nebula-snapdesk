# Nebula uygulamalarının ortak tasarımı

Bu dosya `nebula-fast-video-encoder`, `nebula-snapdesk` ve `nebula-qr-clipboard` depolarında aynıdır. Birini değiştirirseniz diğerlerine de kopyalayın.

## Adlar
- Depo ve klasör: küçük harf, tireli (`nebula-snapdesk`). C# projeleri PascalCase.
- Ürün adı, şirket, site ve sürüm `Directory.Build.targets` dosyasının ürettiği `BuildInfo` sınıfından gelir; elle yazılmaz.

## Pencere
- **Başlık çubuğu, 48 px.** Solda simge ve `Ad - KoyuMavi Teknoloji - aerospace.tr - sürüm`; dar pencerede yalnızca ad. Sağda tema anahtarı, Hakkında, Ayarlar ve pencere düğmeleri.
- **Durum çubuğu, 28 px.** Solda son durum, ortada varsa ilerleme, sağda uygulamaya özgü bilgi (ekran kartı, resim boyutu, bağlı telefon).

## Tema
- Üç seçenek: Sistem, Açık, Koyu. Vurgu rengi Windows ayarından gelir. Android sürümü marka rengini kullanır.
- Tema anahtarı 80 × 32 px, topuzu 24 × 24 px tam daire. Etiketli hali 40 px yüksekliktedir.
- Renkler koda sabit yazılmaz, tema kaynaklarından alınır.

## Tepsi
- Sağ tık menüyü, sol tık pencereyi açar. SnapDesk'te sol tık ekran alıntısı alır.
- Menü sırası: ad ve durum, uygulamanın işlemleri, tema, en altta Ayarlar ve Çıkış simgeleri.
- İlgili satırlar bir kartta toplanır, ayırıcı çizgi yoktur. Satır 40 px, simge kutusu 28 px, kart köşesi 6-8 px.
- Yukarı/aşağı oklar, Enter ve Esc çalışır.

## Hakkında
Sırayla: simge, ad, şirket ve site, sürüm; kısa açıklama; Kaynak kodu, Sorun bildir ve Web sitesi bağlantıları; açılır satırlarda açık kaynak lisansları.
