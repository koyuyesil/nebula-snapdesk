using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Görüntü yükleme, kaydetme ve düzenleme işlemleri.
    /// Tüm sonuçlar 96 DPI, Bgra32 biçiminde ve dondurulmuş (Freeze) olarak döner;
    /// böylece arka plan iş parçacıklarında güvenle kullanılabilir.
    /// </summary>
    internal static class ImageProcessor
    {
        public static readonly string[] SupportedExtensions =
            { ".png", ".jpg", ".jpeg", ".jfif", ".bmp", ".gif", ".tif", ".tiff", ".ico", ".webp" };

        public static bool IsSupported(string path) =>
            SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

        #region Yükleme / Kaydetme

        public static BitmapSource Load(string path) => Decode(ReadFile(path));

        /// <summary>Dosyanın içeriği; başka bir uygulama yazmak için açmış olsa da okunur.</summary>
        public static byte[] ReadFile(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var content = new byte[stream.Length];
            stream.ReadExactly(content);
            return content;
        }

        public static BitmapSource Decode(byte[] file)
        {
            using var stream = new MemoryStream(file, writable: false);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];
            return ToBgra32(ApplyExifOrientation(frame, ReadExifOrientation(frame)));
        }

        public static byte[] EncodePng(BitmapSource source)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var buffer = new MemoryStream();
            encoder.Save(buffer);
            return buffer.ToArray();
        }

        public static void Save(BitmapSource source, string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            BitmapEncoder encoder;
            BitmapSource toEncode = source;
            switch (ext)
            {
                case ".jpg":
                case ".jpeg":
                case ".jfif":
                    encoder = new JpegBitmapEncoder { QualityLevel = 92 };
                    toEncode = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
                    break;
                case ".bmp":
                    encoder = new BmpBitmapEncoder();
                    toEncode = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
                    break;
                case ".tif":
                case ".tiff":
                    encoder = new TiffBitmapEncoder { Compression = TiffCompressOption.Lzw };
                    break;
                case ".gif":
                    encoder = new GifBitmapEncoder();
                    break;
                default:
                    encoder = new PngBitmapEncoder();
                    break;
            }

            encoder.Frames.Add(BitmapFrame.Create(toEncode));

            // Önce belleğe yaz, sonra dosyaya; hata olursa mevcut dosya bozulmaz.
            using var buffer = new MemoryStream();
            encoder.Save(buffer);
            WriteSafely(path, buffer);
        }

        /// <summary>Aynı klasördeki geçici dosyaya yazıp yerine koyar: disk dolsa ya da işlem kesilse de eski dosya bozulmaz.</summary>
        private static void WriteSafely(string path, MemoryStream content)
        {
            string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $".nebula-{Guid.NewGuid():N}.tmp");
            try
            {
                using (FileStream file = File.Create(temp))
                    content.WriteTo(file);
                if (File.Exists(path))
                    File.Replace(temp, path, null);     // izinler ve oluşturma tarihi korunur
                else
                    File.Move(temp, path);
            }
            finally
            {
                File.Delete(temp);      // yerine konduysa zaten yoktur
            }
        }

        private static int ReadExifOrientation(BitmapSource frame)
        {
            try
            {
                if (frame.Metadata is BitmapMetadata metadata &&
                    metadata.ContainsQuery("System.Photo.Orientation") &&
                    metadata.GetQuery("System.Photo.Orientation") is ushort orientation)
                {
                    return orientation;
                }
            }
            catch
            {
                // Bazı biçimler bu sorguyu desteklemiyor; yönlendirme yok sayılır.
            }
            return 1;
        }

        private static BitmapSource ApplyExifOrientation(BitmapSource source, int orientation)
        {
            Transform? transform = orientation switch
            {
                2 => new ScaleTransform(-1, 1),
                3 => new RotateTransform(180),
                4 => new ScaleTransform(1, -1),
                5 => new TransformGroup { Children = { new RotateTransform(90), new ScaleTransform(-1, 1) } },
                6 => new RotateTransform(90),
                7 => new TransformGroup { Children = { new RotateTransform(270), new ScaleTransform(-1, 1) } },
                8 => new RotateTransform(270),
                _ => null
            };
            return transform == null ? source : new TransformedBitmap(source, transform);
        }

        #endregion

        #region Piksel yardımcıları

        public static BitmapSource ToBgra32(BitmapSource source)
        {
            BitmapSource converted = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = converted.PixelWidth, h = converted.PixelHeight;
            var pixels = new byte[w * h * 4];
            converted.CopyPixels(pixels, w * 4, 0);
            return Create(pixels, w, h);
        }

        /// <summary>
        /// Bazı uygulamalar panoya alfa kanalı 0 olan resim koyar (tamamen görünmez olur);
        /// bu durumda resmi opak kabul eder.
        /// </summary>
        public static BitmapSource ToOpaqueIfInvisible(BitmapSource source)
        {
            byte[] px = GetPixels(source, out int w, out int h);
            for (int i = 3; i < px.Length; i += 4)
            {
                if (px[i] != 0)
                    return Create(px, w, h);
            }
            for (int i = 3; i < px.Length; i += 4)
                px[i] = 255;
            return Create(px, w, h);
        }

        private static BitmapSource Create(byte[] pixels, int width, int height)
        {
            var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            bmp.Freeze();
            return bmp;
        }

        private static byte[] GetPixels(BitmapSource source, out int width, out int height)
        {
            BitmapSource bgra = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            width = bgra.PixelWidth;
            height = bgra.PixelHeight;
            var pixels = new byte[width * height * 4];
            bgra.CopyPixels(pixels, width * 4, 0);
            return pixels;
        }

        private static byte ClampByte(double v) => v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5);

        #endregion

        #region Geometrik işlemler

        public static BitmapSource Crop(BitmapSource source, Int32Rect rect) =>
            ToBgra32(new CroppedBitmap(source, rect));

        public static BitmapSource Rotate(BitmapSource source, double angle) =>
            ToBgra32(new TransformedBitmap(source, new RotateTransform(angle)));

        public static BitmapSource FlipHorizontal(BitmapSource source) =>
            ToBgra32(new TransformedBitmap(source, new ScaleTransform(-1, 1)));

        /// <summary>
        /// Bikübik (Catmull-Rom) ayrıştırılabilir yeniden örnekleme. Küçültmede filtre
        /// genişletilerek kenar yumuşatma (antialias) yapılır.
        /// </summary>
        public static BitmapSource Resize(BitmapSource source, int newWidth, int newHeight)
        {
            byte[] src = GetPixels(source, out int w, out int h);
            if (w == newWidth && h == newHeight)
                return Create(src, w, h);

            // Yatay geçiş: w x h -> newWidth x h
            var horizontal = ComputeWeights(w, newWidth);
            var temp = new byte[newWidth * h * 4];
            Parallel.For(0, h, y =>
            {
                int srcRow = y * w * 4, dstRow = y * newWidth * 4;
                for (int x = 0; x < newWidth; x++)
                {
                    int start = horizontal.Start[x], count = horizontal.Count[x], wOff = x * horizontal.Stride;
                    double b = 0, g = 0, r = 0, a = 0;
                    for (int k = 0; k < count; k++)
                    {
                        double weight = horizontal.Weights[wOff + k];
                        int p = srcRow + (start + k) * 4;
                        b += src[p] * weight; g += src[p + 1] * weight; r += src[p + 2] * weight; a += src[p + 3] * weight;
                    }
                    int d = dstRow + x * 4;
                    temp[d] = ClampByte(b); temp[d + 1] = ClampByte(g); temp[d + 2] = ClampByte(r); temp[d + 3] = ClampByte(a);
                }
            });

            // Dikey geçiş: newWidth x h -> newWidth x newHeight
            var vertical = ComputeWeights(h, newHeight);
            var dst = new byte[newWidth * newHeight * 4];
            int rowBytes = newWidth * 4;
            Parallel.For(0, newHeight, y =>
            {
                int start = vertical.Start[y], count = vertical.Count[y], wOff = y * vertical.Stride;
                int dstRow = y * rowBytes;
                var acc = new double[rowBytes];
                for (int k = 0; k < count; k++)
                {
                    double weight = vertical.Weights[wOff + k];
                    int srcRow = (start + k) * rowBytes;
                    for (int i = 0; i < rowBytes; i++)
                        acc[i] += temp[srcRow + i] * weight;
                }
                for (int i = 0; i < rowBytes; i++)
                    dst[dstRow + i] = ClampByte(acc[i]);
            });

            return Create(dst, newWidth, newHeight);
        }

        private sealed record ResampleWeights(int[] Start, int[] Count, double[] Weights, int Stride);

        private static ResampleWeights ComputeWeights(int srcSize, int dstSize)
        {
            double scale = (double)srcSize / dstSize;
            double filterScale = Math.Max(1.0, scale);
            double support = 2.0 * filterScale;
            int stride = (int)Math.Ceiling(support) * 2 + 2;

            var start = new int[dstSize];
            var count = new int[dstSize];
            var weights = new double[dstSize * stride];

            for (int i = 0; i < dstSize; i++)
            {
                double center = (i + 0.5) * scale;
                int min = Math.Max(0, (int)Math.Floor(center - support));
                int max = Math.Min(srcSize, (int)Math.Ceiling(center + support));
                max = Math.Min(max, min + stride);

                double sum = 0;
                for (int x = min; x < max; x++)
                {
                    double weight = Cubic((x + 0.5 - center) / filterScale);
                    weights[i * stride + (x - min)] = weight;
                    sum += weight;
                }
                if (sum != 0)
                {
                    for (int x = min; x < max; x++)
                        weights[i * stride + (x - min)] /= sum;
                }
                start[i] = min;
                count[i] = max - min;
            }
            return new ResampleWeights(start, count, weights, stride);
        }

        private static double Cubic(double x)
        {
            const double a = -0.5;
            x = Math.Abs(x);
            if (x < 1) return ((a + 2) * x - (a + 3)) * x * x + 1;
            if (x < 2) return (((x - 5) * x + 8) * x - 4) * a;
            return 0;
        }

        #endregion

        #region Perspektif düzeltme

        /// <summary>Dört noktayı sol üst, sağ üst, sağ alt, sol alt sırasına koyar.</summary>
        public static Point[] OrderCorners(IReadOnlyList<Point> points)
        {
            double cx = points.Average(p => p.X), cy = points.Average(p => p.Y);
            // Ekran koordinatlarında (y aşağı) açıya göre artan sıra saat yönündedir
            var ordered = points.OrderBy(p => Math.Atan2(p.Y - cy, p.X - cx)).ToArray();
            int tl = Array.IndexOf(ordered, ordered.MinBy(p => p.X + p.Y));
            return Enumerable.Range(0, 4).Select(i => ordered[(tl + i) % 4]).ToArray();
        }

        /// <summary>Köşeler (sıralı) dışbükey ve yeterince büyük bir dörtgen oluşturuyor mu?</summary>
        public static bool IsConvexQuad(Point[] q)
        {
            int sign = 0;
            double area = 0;
            for (int i = 0; i < 4; i++)
            {
                Point a = q[i], b = q[(i + 1) % 4], c = q[(i + 2) % 4];
                double cross = (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
                int s = Math.Sign(cross);
                if (s == 0 || (sign != 0 && s != sign))
                    return false;
                sign = s;
                area += a.X * b.Y - b.X * a.Y;
            }
            return Math.Abs(area) / 2 >= 64;
        }

        /// <summary>
        /// Belgenin dört köşesi (TL, TR, BR, BL; resim piksel koordinatları) verilen dörtgeni
        /// dikdörtgene açar: eğik çekilmiş fotoğraf, düz taranmış gibi olur.
        /// </summary>
        /// <param name="ratioFor">Doğal çıktı boyutundan istenen en-boy oranını döner (null: doğal boyut kalır).</param>
        public static BitmapSource PerspectiveCorrect(BitmapSource source, Point[] corners, Func<double, double, double?>? ratioFor = null)
        {
            byte[] src = GetPixels(source, out int sw, out int sh);

            static double Dist(Point a, Point b) => (a - b).Length;
            int dw = (int)Math.Round(Math.Max(Dist(corners[0], corners[1]), Dist(corners[3], corners[2])));
            int dh = (int)Math.Round(Math.Max(Dist(corners[0], corners[3]), Dist(corners[1], corners[2])));
            if (ratioFor?.Invoke(dw, dh) is { } ratio)
            {
                // Hiçbir yönde çözünürlük kaybetmemek için kısa kalan kenar uzatılır
                if (dw > dh * ratio)
                    dh = (int)Math.Round(dw / ratio);
                else
                    dw = (int)Math.Round(dh * ratio);
            }
            dw = Math.Clamp(dw, 1, 20000);
            dh = Math.Clamp(dh, 1, 20000);

            double[] m = ComputeHomography(
                new[] { new Point(0, 0), new Point(dw, 0), new Point(dw, dh), new Point(0, dh) }, corners);

            var dst = new byte[dw * dh * 4];
            int maxX = sw - 1, maxY = sh - 1;
            Parallel.For(0, dh, y =>
            {
                double v = y + 0.5;
                int row = y * dw * 4;
                for (int x = 0; x < dw; x++)
                {
                    double u = x + 0.5;
                    double z = m[6] * u + m[7] * v + 1;
                    double sx = (m[0] * u + m[1] * v + m[2]) / z - 0.5;
                    double sy = (m[3] * u + m[4] * v + m[5]) / z - 0.5;

                    sx = Math.Clamp(sx, 0, maxX);
                    sy = Math.Clamp(sy, 0, maxY);
                    int x0 = (int)sx, y0 = (int)sy;
                    int x1 = Math.Min(x0 + 1, maxX), y1 = Math.Min(y0 + 1, maxY);
                    double fx = sx - x0, fy = sy - y0;

                    int p00 = (y0 * sw + x0) * 4, p10 = (y0 * sw + x1) * 4;
                    int p01 = (y1 * sw + x0) * 4, p11 = (y1 * sw + x1) * 4;
                    int d = row + x * 4;
                    for (int c = 0; c < 4; c++)
                    {
                        double top = src[p00 + c] + (src[p10 + c] - src[p00 + c]) * fx;
                        double bottom = src[p01 + c] + (src[p11 + c] - src[p01 + c]) * fx;
                        dst[d + c] = ClampByte(top + (bottom - top) * fy);
                    }
                }
            });

            return Create(dst, dw, dh);
        }

        /// <summary>from[i] -> to[i] eşlemesini yapan 3x3 homografi (h33 = 1); 8 elemanlı dizi döner.</summary>
        private static double[] ComputeHomography(Point[] from, Point[] to)
        {
            var a = new double[8, 9];
            for (int i = 0; i < 4; i++)
            {
                double x = from[i].X, y = from[i].Y, X = to[i].X, Y = to[i].Y;
                int r = i * 2;
                a[r, 0] = x; a[r, 1] = y; a[r, 2] = 1; a[r, 6] = -x * X; a[r, 7] = -y * X; a[r, 8] = X;
                a[r + 1, 3] = x; a[r + 1, 4] = y; a[r + 1, 5] = 1; a[r + 1, 6] = -x * Y; a[r + 1, 7] = -y * Y; a[r + 1, 8] = Y;
            }

            // Kısmi pivotlamalı Gauss eliminasyonu
            for (int col = 0; col < 8; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < 8; r++)
                    if (Math.Abs(a[r, col]) > Math.Abs(a[pivot, col])) pivot = r;
                if (Math.Abs(a[pivot, col]) < 1e-12)
                    throw new InvalidOperationException(Localization.Loc.T("Msg_InvalidQuad"));
                if (pivot != col)
                    for (int k = 0; k < 9; k++) (a[col, k], a[pivot, k]) = (a[pivot, k], a[col, k]);

                for (int r = 0; r < 8; r++)
                {
                    if (r == col) continue;
                    double f = a[r, col] / a[col, col];
                    if (f == 0) continue;
                    for (int k = col; k < 9; k++) a[r, k] -= f * a[col, k];
                }
            }

            var h = new double[8];
            for (int i = 0; i < 8; i++) h[i] = a[i, 8] / a[i, i];
            return h;
        }

        /// <summary>
        /// Basit belge algılama: küçültülmüş gri resimde Otsu eşiğiyle parlak (kağıt) bölgeyi ayırır,
        /// en büyük bağlı bölgenin uç noktalarını köşe olarak alır. Bulamazsa null döner.
        /// </summary>
        public static Point[]? DetectDocument(BitmapSource source) => DetectDocumentCorners(source)?.Corners;

        /// <summary>
        /// Köşelerle birlikte sonucun güvenilir olup olmadığını döner: parlak bölge gerçekten dörtgense
        /// alanı, köşelerin çizdiği dörtgeninkine yakındır.
        /// </summary>
        public static (Point[] Corners, bool Certain)? DetectDocumentCorners(BitmapSource source)
        {
            byte[] px = GetPixels(source, out int w, out int h);
            int scale = Math.Max(1, (int)Math.Ceiling(Math.Max(w, h) / 320.0));
            int sw = w / scale, sh = h / scale;
            if (sw < 16 || sh < 16)
                return null;

            // Küçült + gri
            var gray = new float[sw * sh];
            for (int sy = 0; sy < sh; sy++)
            {
                for (int sx = 0; sx < sw; sx++)
                {
                    double sum = 0;
                    for (int y = sy * scale; y < (sy + 1) * scale; y++)
                    {
                        int p = (y * w + sx * scale) * 4;
                        for (int x = 0; x < scale; x++, p += 4)
                            sum += 0.114 * px[p] + 0.587 * px[p + 1] + 0.299 * px[p + 2];
                    }
                    gray[sy * sw + sx] = (float)(sum / (scale * scale));
                }
            }
            gray = BoxBlur(gray, sw, sh, 2);

            // Otsu eşiği
            var hist = new int[256];
            foreach (float g in gray) hist[Math.Clamp((int)g, 0, 255)]++;
            int total = gray.Length;
            double sumAll = 0;
            for (int i = 0; i < 256; i++) sumAll += i * (double)hist[i];
            double sumB = 0, bestVar = -1;
            int wB = 0, threshold = 128;
            for (int t = 0; t < 256; t++)
            {
                wB += hist[t];
                if (wB == 0) continue;
                int wF = total - wB;
                if (wF == 0) break;
                sumB += t * (double)hist[t];
                double mB = sumB / wB, mF = (sumAll - sumB) / wF;
                double between = (double)wB * wF * (mB - mF) * (mB - mF);
                if (between > bestVar) { bestVar = between; threshold = t; }
            }

            // En büyük parlak bağlı bölge
            var label = new int[sw * sh];
            int bestLabel = 0, bestSize = 0, current = 0;
            var queue = new Queue<int>();
            for (int i = 0; i < label.Length; i++)
            {
                if (label[i] != 0 || gray[i] <= threshold) continue;
                current++;
                int size = 0;
                label[i] = current;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int q = queue.Dequeue();
                    size++;
                    int qx = q % sw, qy = q / sw;
                    if (qx > 0) Visit(q - 1);
                    if (qx < sw - 1) Visit(q + 1);
                    if (qy > 0) Visit(q - sw);
                    if (qy < sh - 1) Visit(q + sw);
                }
                if (size > bestSize) { bestSize = size; bestLabel = current; }

                void Visit(int n)
                {
                    if (label[n] == 0 && gray[n] > threshold)
                    {
                        label[n] = current;
                        queue.Enqueue(n);
                    }
                }
            }

            double fraction = (double)bestSize / total;
            if (bestLabel == 0 || fraction < 0.08 || fraction > 0.97)
                return null;

            // Uç noktalar: sol üst = min(x+y), sağ alt = max(x+y), sağ üst = max(x-y), sol alt = min(x-y)
            Point tl = default, tr = default, br = default, bl = default;
            double minSum = double.MaxValue, maxSum = double.MinValue, maxDiff = double.MinValue, minDiff = double.MaxValue;
            // Satırın ilk ve son pikseli arası sayılır: sayfadaki koyu resim ve yazılar alanı küçültmesin
            double area = 0;
            int rowOf = -1, rowStart = 0, rowEnd = 0;
            for (int i = 0; i < label.Length; i++)
            {
                if (label[i] != bestLabel) continue;
                if (i / sw != rowOf)
                {
                    if (rowOf >= 0) area += rowEnd - rowStart + 1;
                    rowOf = i / sw;
                    rowStart = i % sw;
                }
                rowEnd = i % sw;
                double x = i % sw + 0.5, y = i / sw + 0.5;
                double s = x + y, d = x - y;
                if (s < minSum) { minSum = s; tl = new Point(x, y); }
                if (s > maxSum) { maxSum = s; br = new Point(x, y); }
                if (d > maxDiff) { maxDiff = d; tr = new Point(x, y); }
                if (d < minDiff) { minDiff = d; bl = new Point(x, y); }
            }

            area += rowEnd - rowStart + 1;

            double quadArea = Math.Abs((br.X - tl.X) * (bl.Y - tr.Y) - (bl.X - tr.X) * (br.Y - tl.Y)) / 2;
            // Köşe resmin kenarındaysa sayfa kadrajdan taşmış ya da ışık farkı sayfa sanılmış olabilir
            bool touchesEdge = new[] { tl, tr, br, bl }.Any(p => p.X < 1 || p.Y < 1 || p.X > sw - 1 || p.Y > sh - 1);
            bool certain = !touchesEdge && quadArea > 0 && area / quadArea is > 0.88 and < 1.12;

            Point[] corners = new[] { tl, tr, br, bl }
                .Select(p => new Point(Math.Clamp(p.X * scale, 0, w), Math.Clamp(p.Y * scale, 0, h)))
                .ToArray();
            return IsConvexQuad(corners) ? (corners, certain) : null;
        }

        #endregion

        #region Belge rengini geliştir

        /// <summary>
        /// Taranmış / fotoğrafı çekilmiş belgeleri temizler:
        /// 1) Kağıdın aydınlatmasını (gölge, sarımsı ton, vinyet) tahmin eder,
        /// 2) Her pikseli bu arka plana bölerek kağıdı düzgün beyaza çeker,
        /// 3) Siyah/beyaz noktaları ayarlayıp yazıyı koyulaştırır, renkleri (mühür, vurgu) canlandırır.
        /// </summary>
        public static BitmapSource EnhanceDocument(BitmapSource source)
        {
            byte[] px = GetPixels(source, out int w, out int h);

            // --- 1. Arka plan (kağıt) tahmini: küçült -> maksimum filtre (yazıyı sil) -> bulanıklaştır
            int scale = Math.Max(1, (int)Math.Ceiling(Math.Max(w, h) / 400.0));
            int sw = (w + scale - 1) / scale, sh = (h + scale - 1) / scale;
            var background = new float[3][];
            for (int c = 0; c < 3; c++) background[c] = new float[sw * sh];

            Parallel.For(0, sh, sy =>
            {
                int y0 = sy * scale, y1 = Math.Min(h, y0 + scale);
                for (int sx = 0; sx < sw; sx++)
                {
                    int x0 = sx * scale, x1 = Math.Min(w, x0 + scale);
                    double b = 0, g = 0, r = 0; int n = 0;
                    for (int y = y0; y < y1; y++)
                    {
                        int p = (y * w + x0) * 4;
                        for (int x = x0; x < x1; x++, p += 4)
                        {
                            b += px[p]; g += px[p + 1]; r += px[p + 2]; n++;
                        }
                    }
                    int i = sy * sw + sx;
                    background[0][i] = (float)(b / n);
                    background[1][i] = (float)(g / n);
                    background[2][i] = (float)(r / n);
                }
            });

            // Renkli mürekkebin (mavi kalem, mühür) arka planı boyamaması için kanallar ayrı ayrı değil,
            // pencere içindeki en parlak (kağıt) pikselin rengi birlikte alınır.
            const int TextRadius = 5;
            float[][] cells = background;
            background = MaxFilterByLuminance(cells, sw, sh, TextRadius);
            // Pencereden geniş koyu / renkli alanlar (başlık bandı, resim) yazı gibi silinmez; kağıt sayılırsa beyaza çekilir.
            bool[] paper = FindPaper(background, sw, sh);
            FillFromPaper(background, paper, sw, sh);
            // Filtre alanları TextRadius kadar daraltmış, içlerindeki açık renk yazının çevresini de kağıt gibi göstermişti
            bool[] content = Grow(Array.ConvertAll(paper, p => !p), sw, sh, TextRadius);
            ExtendContent(content, cells, background, sw, sh);
            bool[] nearContent = Grow(content, sw, sh, 1);
            Parallel.For(0, 3, c =>
            {
                float[] plane = BoxBlur(background[c], sw, sh, 6);
                plane = BoxBlur(plane, sw, sh, 6);
                background[c] = plane;
            });

            // Her tam çözünürlük satırı/sütunu için çift doğrusal örnekleme indeksleri
            var xi0 = new int[w]; var xi1 = new int[w]; var xf = new float[w];
            for (int x = 0; x < w; x++) Bilinear(x, scale, sw, out xi0[x], out xi1[x], out xf[x]);
            var yi0 = new int[h]; var yi1 = new int[h]; var yf = new float[h];
            for (int y = 0; y < h; y++) Bilinear(y, scale, sh, out yi0[y], out yi1[y], out yf[y]);

            float[] contentWeight = Array.ConvertAll(content, c => c ? 1f : 0f);

            float SampleBackground(int c, int x, int y) => Math.Max(1f, Sample(background[c], x, y));

            float Sample(float[] p, int x, int y)
            {
                int r0 = yi0[y] * sw, r1 = yi1[y] * sw;
                float top = p[r0 + xi0[x]] + (p[r0 + xi1[x]] - p[r0 + xi0[x]]) * xf[x];
                float bottom = p[r1 + xi0[x]] + (p[r1 + xi1[x]] - p[r1 + xi0[x]]) * xf[x];
                return top + (bottom - top) * yf[y];
            }

            // --- 2. Siyah noktayı bulmak için normalize edilmiş parlaklık histogramı (örneklemeli)
            const int Bins = 1024;
            var histogram = new long[Bins];
            int step = Math.Max(1, (int)Math.Sqrt((double)w * h / 400_000));
            long samples = 0;
            for (int y = 0; y < h; y += step)
            {
                for (int x = 0; x < w; x += step)
                {
                    if (nearContent[y / scale * sw + x / scale])
                        continue;       // siyah nokta yazıdan bulunur; koyu bir bant onu kaydırmasın
                    int p = (y * w + x) * 4;
                    double lum = 0.114 * Math.Min(1, px[p] / SampleBackground(0, x, y))
                               + 0.587 * Math.Min(1, px[p + 1] / SampleBackground(1, x, y))
                               + 0.299 * Math.Min(1, px[p + 2] / SampleBackground(2, x, y));
                    histogram[Math.Min(Bins - 1, (int)(lum * (Bins - 1)))]++;
                    samples++;
                }
            }

            double blackPoint = 0;
            long cumulative = 0, target = (long)(samples * 0.01);
            for (int i = 0; i < Bins; i++)
            {
                cumulative += histogram[i];
                if (cumulative >= target) { blackPoint = (double)i / (Bins - 1); break; }
            }
            blackPoint = Math.Clamp(blackPoint, 0.0, 0.55);
            const double WhitePoint = 0.90; // kağıt dokusunu/gürültüsünü beyaza çeker
            const double Gamma = 1.35;      // ara tonları (yazıyı) koyulaştırır
            const double Saturation = 1.25;

            // Oran -> çıkış değeri için arama tablosu
            var lut = new float[Bins];
            for (int i = 0; i < Bins; i++)
            {
                double ratio = (double)i / (Bins - 1);
                double t = Math.Clamp((ratio - blackPoint) / (WhitePoint - blackPoint), 0, 1);
                lut[i] = (float)(Math.Pow(t, Gamma) * 255.0);
            }

            static float Natural(float ratio) => Math.Min(255f, ratio * (float)(255 / WhitePoint));

            // --- 3. Çıkış
            var output = new byte[px.Length];
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int p = (y * w + x) * 4;
                    float rb = px[p] / SampleBackground(0, x, y);
                    float rg = px[p + 1] / SampleBackground(1, x, y);
                    float rr = px[p + 2] / SampleBackground(2, x, y);
                    float b = lut[Math.Min(Bins - 1, (int)(rb * (Bins - 1)))];
                    float g = lut[Math.Min(Bins - 1, (int)(rg * (Bins - 1)))];
                    float r = lut[Math.Min(Bins - 1, (int)(rr * (Bins - 1)))];
                    double saturation = Saturation;

                    // Geniş renkli alan ve resimler yazı gibi koyulaştırılmaz, yalnızca ışığı düzeltilir
                    float natural = Sample(contentWeight, x, y);
                    if (natural > 0)
                    {
                        b += (Natural(rb) - b) * natural;
                        g += (Natural(rg) - g) * natural;
                        r += (Natural(rr) - r) * natural;
                        saturation += (1 - Saturation) * natural;
                    }

                    float gray = 0.114f * b + 0.587f * g + 0.299f * r;
                    output[p] = ClampByte(gray + (b - gray) * saturation);
                    output[p + 1] = ClampByte(gray + (g - gray) * saturation);
                    output[p + 2] = ClampByte(gray + (r - gray) * saturation);
                    output[p + 3] = px[p + 3];
                }
            });

            return Create(output, w, h);
        }

        /// <summary>
        /// Arka plan haritasında kağıt olan hücreleri bulur. Işık kağıt üzerinde yavaş değişir; bu yüzden harita, komşular arasında
        /// ani parlaklık ya da renk farkı olmayan bölgelere ayrılır. En büyük ve parlak bölge kağıttır. Diğerleri yalnızca
        /// kağıtla aynı tondaysa ve çok koyu değilse (sert kenarlı gölge, bantla ayrılmış sayfa parçası) kağıt sayılır.
        /// </summary>
        private static bool[] FindPaper(float[][] map, int w, int h)
        {
            const float MinStep = 0.85f, MaxColorStep = 0.06f;          // komşu hücreler arasında
            const float MinShadow = 0.5f, MaxColorShift = 0.12f;        // bölge ile kağıt arasında

            float Lum(float[][] m, int i) => Math.Max(1f, 0.114f * m[0][i] + 0.587f * m[1][i] + 0.299f * m[2][i]);
            float ColorDifference(float[][] a, int i, float[][] b, int j)
            {
                float la = Lum(a, i), lb = Lum(b, j), max = 0;
                for (int c = 0; c < 3; c++)
                    max = Math.Max(max, Math.Abs(a[c][i] / la - b[c][j] / lb));
                return max;
            }
            bool Smooth(int i, int j)
            {
                float a = Lum(map, i), b = Lum(map, j);
                return Math.Min(a, b) >= MinStep * Math.Max(a, b) && ColorDifference(map, i, map, j) <= MaxColorStep;
            }

            // Bölgelere ayırma
            var region = new int[w * h];
            Array.Fill(region, -1);
            var weights = new List<double>();
            var queue = new Queue<int>();
            for (int start = 0; start < region.Length; start++)
            {
                if (region[start] >= 0)
                    continue;
                int id = weights.Count;
                double weight = 0;
                region[start] = id;
                queue.Enqueue(start);
                while (queue.TryDequeue(out int i))
                {
                    weight += (double)Lum(map, i) * Lum(map, i);
                    int x = i % w;
                    if (x > 0) Visit(i, i - 1);
                    if (x < w - 1) Visit(i, i + 1);
                    if (i >= w) Visit(i, i - w);
                    if (i < region.Length - w) Visit(i, i + w);
                }
                weights.Add(weight);

                void Visit(int from, int to)
                {
                    if (region[to] >= 0 || !Smooth(from, to))
                        return;
                    region[to] = id;
                    queue.Enqueue(to);
                }
            }

            int main = weights.IndexOf(weights.Max());
            bool[] paper = Array.ConvertAll(region, id => id == main);
            if (weights.Count == 1)
                return paper;

            // Diğer bölgeleri, bulundukları yerdeki beklenen kağıt rengiyle karşılaştır
            float[][] expected = Array.ConvertAll(map, plane => (float[])plane.Clone());
            FillFromPaper(expected, paper, w, h);
            var count = new int[weights.Count];
            var ratio = new double[weights.Count];
            var shift = new double[weights.Count];
            var solid = new bool[weights.Count];        // kenar geçişindeki ince şeritler değil, gerçek alan
            for (int i = 0; i < region.Length; i++)
            {
                int id = region[i];
                count[id]++;
                ratio[id] += Lum(map, i) / Lum(expected, i);
                shift[id] += ColorDifference(map, i, expected, i);
                solid[id] = solid[id] || IsInside(i);
            }
            for (int i = 0; i < region.Length; i++)
            {
                int id = region[i];
                paper[i] = paper[i] || (solid[id] && ratio[id] / count[id] >= MinShadow && shift[id] / count[id] <= MaxColorShift);
            }
            return paper;

            bool IsInside(int i)
            {
                const int radius = 2;
                int x = i % w, y = i / w;
                if (x < radius || y < radius || x >= w - radius || y >= h - radius)
                    return false;
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                        if (region[i + dy * w + dx] != region[i])
                            return false;
                return true;
            }
        }

        /// <summary>Kağıt olmayan hücreleri çevredeki kağıdın rengiyle doldurur (kademeli küçültüp büyüterek, yumuşak geçişli).</summary>
        private static void FillFromPaper(float[][] map, bool[] paper, int w, int h)
        {
            if (Array.TrueForAll(paper, p => p))
                return;
            Parallel.For(0, map.Length, c =>
            {
                float[] filled = Fill(map[c], Array.ConvertAll(paper, p => p ? 1f : 0f), w, h);
                for (int i = 0; i < paper.Length; i++)
                    if (!paper[i])
                        map[c][i] = filled[i];
            });

            static float[] Fill(float[] values, float[] weight, int w, int h)
            {
                if (w == 1 && h == 1)
                    return values;
                int hw = (w + 1) / 2, hh = (h + 1) / 2;
                var sum = new float[hw * hh];
                var total = new float[hw * hh];
                for (int i = 0; i < values.Length; i++)
                {
                    int o = i / w / 2 * hw + i % w / 2;
                    sum[o] += values[i] * weight[i];
                    total[o] += weight[i];
                }
                for (int o = 0; o < sum.Length; o++)
                {
                    if (total[o] > 0)
                        sum[o] /= total[o];
                    total[o] = Math.Min(1, total[o]);
                }
                float[] half = Fill(sum, total, hw, hh);

                var result = new float[values.Length];
                for (int y = 0; y < h; y++)
                {
                    Bilinear(y, 2, hh, out int y0, out int y1, out float fy);
                    for (int x = 0; x < w; x++)
                    {
                        Bilinear(x, 2, hw, out int x0, out int x1, out float fx);
                        float top = half[y0 * hw + x0] + (half[y0 * hw + x1] - half[y0 * hw + x0]) * fx;
                        float bottom = half[y1 * hw + x0] + (half[y1 * hw + x1] - half[y1 * hw + x0]) * fx;
                        int i = y * w + x;
                        result[i] = values[i] * weight[i] + (top + (bottom - top) * fy) * (1 - weight[i]);
                    }
                }
                return result;
            }
        }

        /// <summary>
        /// Alanları, kağıttan koyu olan bitişik hücrelere yayar (ör. üzerinde beyaz başlık olan bant). Tablo çizgisi gibi ince
        /// şeritlerden geçmez; yoksa alana değen tablonun yazısı da alan sayılırdı.
        /// </summary>
        private static void ExtendContent(bool[] content, float[][] cells, float[][] paperColor, int w, int h)
        {
            if (!content.Contains(true))
                return;
            const float MaxRatio = 0.85f;
            const int MinDarkNeighbours = 7;        // 3x3 komşulukta

            float Lum(float[][] m, int i) => 0.114f * m[0][i] + 0.587f * m[1][i] + 0.299f * m[2][i];
            var dark = new bool[w * h];
            for (int i = 0; i < dark.Length; i++)
                dark[i] = Lum(cells, i) < MaxRatio * Lum(paperColor, i);

            bool IsWide(int x, int y)
            {
                int count = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (dark[Math.Clamp(y + dy, 0, h - 1) * w + Math.Clamp(x + dx, 0, w - 1)])
                            count++;
                return count >= MinDarkNeighbours;
            }

            var added = new bool[w * h];
            var queue = new Queue<int>();
            for (int i = 0; i < content.Length; i++)
                if (content[i])
                    queue.Enqueue(i);
            while (queue.TryDequeue(out int i))
            {
                int x = i % w, y = i / w;
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }

            // Yayılma alanın kenarından ve harflerin dibinden bir hücre içeride durur
            bool[] grown = Grow(added, w, h, 1);
            for (int i = 0; i < content.Length; i++)
                content[i] |= grown[i];

            FillSmallHoles(content, w, h);

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h)
                    return;
                int i = y * w + x;
                if (content[i] || added[i] || !dark[i] || !IsWide(x, y))
                    return;
                added[i] = true;
                queue.Enqueue(i);
            }
        }

        /// <summary>
        /// Alanın içinde kapalı kalan küçük delikleri (açık renk harfler ve harflerin içi) alana katar.
        /// Büyükler kalır: koyu masanın ortasındaki sayfa da bir "deliktir".
        /// </summary>
        private static void FillSmallHoles(bool[] content, int w, int h)
        {
            const int MaxSize = 40;     // hücre; uzun kenar yaklaşık 400 hücredir
            var seen = (bool[])content.Clone();
            var hole = new List<int>();
            for (int start = 0; start < seen.Length; start++)
            {
                if (seen[start])
                    continue;
                hole.Clear();
                hole.Add(start);
                seen[start] = true;
                int left = w, right = -1, top = h, bottom = -1;
                for (int k = 0; k < hole.Count; k++)
                {
                    int x = hole[k] % w, y = hole[k] / w;
                    (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
                    if (x > 0) Visit(hole[k] - 1);
                    if (x < w - 1) Visit(hole[k] + 1);
                    if (y > 0) Visit(hole[k] - w);
                    if (y < h - 1) Visit(hole[k] + w);
                }
                bool open = left == 0 || top == 0 || right == w - 1 || bottom == h - 1;
                if (!open && right - left < MaxSize && bottom - top < MaxSize)
                    hole.ForEach(i => content[i] = true);
            }

            void Visit(int i)
            {
                if (seen[i])
                    return;
                seen[i] = true;
                hole.Add(i);
            }
        }

        /// <summary>İşaretli alanları her yönde verilen kadar genişletir.</summary>
        private static bool[] Grow(bool[] mask, int w, int h, int radius)
        {
            var grown = new bool[mask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i])
                    continue;
                int x = i % w, y = i / w;
                int x0 = Math.Max(0, x - radius), x1 = Math.Min(w - 1, x + radius);
                for (int yy = Math.Max(0, y - radius); yy <= Math.Min(h - 1, y + radius); yy++)
                    Array.Fill(grown, true, yy * w + x0, x1 - x0 + 1);
            }
            return grown;
        }

        private static void Bilinear(int i, int scale, int size, out int i0, out int i1, out float frac)
        {
            double f = Math.Clamp((i + 0.5) / scale - 0.5, 0, size - 1);
            i0 = (int)f;
            i1 = Math.Min(i0 + 1, size - 1);
            frac = (float)(f - i0);
        }

        /// <summary>
        /// Ayrıştırılabilir "en parlak komşu" filtresi: her pencerede parlaklığı en yüksek
        /// pikselin B, G, R değerlerini birlikte seçer (renk tonu korunur, yazı silinir).
        /// </summary>
        private static float[][] MaxFilterByLuminance(float[][] src, int w, int h, int radius)
        {
            static float Lum(float[][] p, int i) => 0.114f * p[0][i] + 0.587f * p[1][i] + 0.299f * p[2][i];

            float[][] Pass(float[][] input, bool horizontal)
            {
                var output = new float[3][];
                for (int c = 0; c < 3; c++) output[c] = new float[w * h];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int a = horizontal ? Math.Max(0, x - radius) : Math.Max(0, y - radius);
                        int b = horizontal ? Math.Min(w - 1, x + radius) : Math.Min(h - 1, y + radius);
                        int best = y * w + x;
                        float bestLum = -1;
                        for (int k = a; k <= b; k++)
                        {
                            int i = horizontal ? y * w + k : k * w + x;
                            float l = Lum(input, i);
                            if (l > bestLum) { bestLum = l; best = i; }
                        }
                        int o = y * w + x;
                        output[0][o] = input[0][best];
                        output[1][o] = input[1][best];
                        output[2][o] = input[2][best];
                    }
                }
                return output;
            }

            return Pass(Pass(src, horizontal: true), horizontal: false);
        }

        private static float[] BoxBlur(float[] src, int w, int h, int radius)
        {
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sum = 0; int n = 0;
                    for (int k = Math.Max(0, x - radius); k <= Math.Min(w - 1, x + radius); k++) { sum += src[y * w + k]; n++; }
                    tmp[y * w + x] = sum / n;
                }
            }
            for (int y = 0; y < h; y++)
            {
                int a = Math.Max(0, y - radius), b = Math.Min(h - 1, y + radius);
                for (int x = 0; x < w; x++)
                {
                    float sum = 0;
                    for (int k = a; k <= b; k++) sum += tmp[k * w + x];
                    dst[y * w + x] = sum / (b - a + 1);
                }
            }
            return dst;
        }

        #endregion
    }
}
