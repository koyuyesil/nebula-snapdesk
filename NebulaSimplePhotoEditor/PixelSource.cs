using System.IO;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Bellekten bırakılabilen resim. Açılmış pikseller büyüktür (12 MP ≈ 48 MB); gerektiğinde sıkıştırılmış veriden ya da
    /// önceki resme aynı işlem uygulanarak kayıpsız biçimde yeniden üretilir. İş parçacığı güvenlidir.
    /// </summary>
    internal sealed class PixelSource
    {
        private readonly object gate = new();
        private Func<BitmapSource>? recreate;       // null: henüz sıkıştırılmadı, yalnızca açık pikseller var
        private BitmapSource? pixels;
        private WeakReference<BitmapSource>? released;

        public int Width { get; }
        public int Height { get; }
        public long Bytes => 4L * Width * Height;
        public bool IsLoaded { get { lock (gate) return pixels != null; } }

        private PixelSource(BitmapSource bitmap, Func<BitmapSource>? recreate)
        {
            pixels = bitmap;
            this.recreate = recreate;
            Width = bitmap.PixelWidth;
            Height = bitmap.PixelHeight;
            PixelCache.Touch(this);
        }

        private PixelSource(int width, int height, Func<BitmapSource> recreate)
        {
            this.recreate = recreate;
            Width = width;
            Height = height;
        }

        public static PixelSource From(BitmapSource bitmap) => new(bitmap, null);

        /// <summary>
        /// Dosyanın sıkıştırılmış hali bellekte kalır: dosya sonradan silinse, değişse ya da üzerine yazılsa da
        /// özgün resme dönülebilir.
        /// </summary>
        public static PixelSource FromFile(string path)
        {
            byte[] file = ImageProcessor.ReadFile(path);
            return new(ImageProcessor.Decode(file), () => ImageProcessor.Decode(file));
        }

        /// <summary>İşlemi şimdi uygular; sonuç bellekten bırakılırsa aynı işlemle yeniden üretilir.</summary>
        /// <param name="ready">Sonuç zaten hesaplandıysa.</param>
        public PixelSource Derive(Func<BitmapSource, BitmapSource> operation, BitmapSource? ready = null) =>
            new(ready ?? operation(Get()), () => operation(Get()));

        /// <summary>Boyutu bilinen işlemi, sonucu ilk istendiğinde uygular.</summary>
        public PixelSource DeriveLater(int width, int height, Func<BitmapSource, BitmapSource> operation) =>
            new(width, height, () => operation(Get()));

        /// <summary>Açık pikseller; bırakılmışsa yeniden üretilir (kısa sürer ama arayüzde gerekmedikçe çağrılmamalı).</summary>
        public BitmapSource Get()
        {
            BitmapSource result;
            lock (gate)
                result = pixels ??= released?.TryGetTarget(out BitmapSource? alive) == true ? alive : recreate!();
            PixelCache.Touch(this);
            return result;
        }

        /// <summary>Açık pikselleri bırakır; yeniden üretilemiyorsa önce kayıpsız sıkıştırır (yavaş olabilir).</summary>
        public void Release()
        {
            lock (gate)
            {
                if (pixels == null)
                    return;
                if (recreate == null)
                {
                    byte[] png = ImageProcessor.EncodePng(pixels);
                    recreate = () => ImageProcessor.Decode(png);
                }
                released = new(pixels);     // ekranda gösteriliyorsa ikinci kopyası üretilmesin
                pixels = null;
            }
        }
    }

    /// <summary>
    /// Açık piksellerin toplamını sınırlar: sınır aşılınca en uzun süredir kullanılmayanlar bırakılır.
    /// Sekmeler, geri alma geçmişi ve komşu sekmeler aynı bütçeyi paylaşır.
    /// </summary>
    internal static class PixelCache
    {
        /// <summary>Toplam sınır (bayt): yaklaşık on adet 12 MP resim.</summary>
        public const long Budget = 512L << 20;

        private const long CollectAfter = 192L << 20;
        private static long uncollected;

        private static readonly object gate = new();
        private static readonly List<WeakReference<PixelSource>> recent = [];   // son kullanılan sonda; kapanan sekmeleri tutmaz

        /// <summary>Kullanıldı olarak işaretler; sınır aşıldıysa fazlalığı arka planda bırakır.</summary>
        public static void Touch(PixelSource source)
        {
            var victims = new List<PixelSource>();
            lock (gate)
            {
                recent.RemoveAll(r => !r.TryGetTarget(out PixelSource? s) || ReferenceEquals(s, source));
                long total = source.Bytes;
                // Yeniden eskiye: bütçeye sığanlar kalır
                for (int i = recent.Count - 1; i >= 0; i--)
                {
                    if (!recent[i].TryGetTarget(out PixelSource? s))
                        continue;
                    total += s.Bytes;
                    if (total <= Budget)
                        continue;
                    victims.Add(s);
                    recent.RemoveAt(i);
                }
                recent.Add(new(source));
            }
            if (victims.Count > 0)
                Task.Run(() => ReleaseAll(victims));
        }

        private static void ReleaseAll(List<PixelSource> victims)
        {
            foreach (PixelSource victim in victims)
                victim.Release();

            // Resim belleği yönetilen yığının dışındadır; çöp toplayıcı baskıyı görmeyip gecikir. Birikince uyarılır.
            if (Interlocked.Add(ref uncollected, victims.Sum(v => v.Bytes)) < CollectAfter)
                return;
            Interlocked.Exchange(ref uncollected, 0);
            Collect();
        }

        /// <summary>Artık kullanılmayan resim belleğini arka planda geri verir.</summary>
        public static void Collect() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
    }
}
