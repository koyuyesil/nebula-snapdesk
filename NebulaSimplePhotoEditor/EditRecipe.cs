using System.Windows;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    internal enum Aspect { Free, Square, R4x3, R3x2, R16x9, A4 }

    internal enum PageOrientation { Auto, Portrait, Landscape }

    /// <summary>Köşelerin kaynağı: bulunamadı, bulundu, bulundu ama şüpheli, kullanıcı yerleştirdi.</summary>
    internal enum CornerSource { None, Detected, Uncertain, User }

    /// <summary>Belgenin dört köşesi, resim pikselinde.</summary>
    internal readonly record struct Quad(Point TopLeft, Point TopRight, Point BottomRight, Point BottomLeft)
    {
        public static Quad From(IReadOnlyList<Point> p) => new(p[0], p[1], p[2], p[3]);
        public static Quad From(Rect r) => new(r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft);
        public Point[] ToArray() => [TopLeft, TopRight, BottomRight, BottomLeft];
    }

    /// <summary>
    /// Kaydedilene kadar resme işlenmeyen ayarlar. Böylece köşe ve oran, kalite kaybı olmadan
    /// istenildiği kadar değiştirilebilir. Sonucu <see cref="RecipeRenderer"/> üretir.
    /// </summary>
    internal sealed record EditRecipe
    {
        public static readonly EditRecipe Empty = new();

        public Aspect Aspect { get; init; }
        public PageOrientation Orientation { get; init; }
        public bool Perspective { get; init; }
        public bool Whiten { get; init; }

        /// <summary>Sonucun ölçeği (1 = %100); en son uygulanır.</summary>
        public double Scale { get; init; } = 1;

        public Quad? Corners { get; init; }
        public CornerSource CornerSource { get; init; }

        /// <summary>Kullanıcı bulunamayan / şüpheli köşeleri görüp onayladı.</summary>
        public bool Confirmed { get; init; }

        /// <summary>Perspektif kapalıyken elle taşınmış kırpma alanı; null: ortalanmış.</summary>
        public Rect? Crop { get; init; }

        public bool HasGeometry => Perspective || Aspect != Aspect.Free;
        public bool IsEmpty => !HasGeometry && !Whiten && Scale == 1;
        public bool NeedsReview => Perspective && !Confirmed && CornerSource is (CornerSource.None or CornerSource.Uncertain);

        /// <summary>Sonucun en-boy oranı; Serbest için null. Auto yönü, verilen boyutun yönünü izler.</summary>
        public double? RatioFor(double width, double height)
        {
            double longSide = Aspect switch
            {
                Aspect.Square => 1,
                Aspect.R4x3 => 4.0 / 3,
                Aspect.R3x2 => 3.0 / 2,
                Aspect.R16x9 => 16.0 / 9,
                Aspect.A4 => 297.0 / 210,
                _ => 0
            };
            if (longSide == 0)
                return null;
            bool portrait = Orientation == PageOrientation.Portrait || (Orientation == PageOrientation.Auto && height > width);
            return portrait ? 1 / longSide : longSide;
        }

        /// <summary>Köşe kullanılmadığında çıktıya giren alan (resim pikselinde).</summary>
        public Rect CropFor(double width, double height)
        {
            if (!Perspective && Crop is { } crop)
                return crop;
            if (RatioFor(width, height) is not { } ratio)
                return new Rect(0, 0, width, height);
            double w = Math.Min(width, height * ratio), h = w / ratio;
            return new Rect((width - w) / 2, (height - h) / 2, w, h);
        }

        /// <summary>Oran ya da yön değişince elle taşınmış kırpma alanı geçersizleşir.</summary>
        public EditRecipe WithAspect(Aspect aspect, PageOrientation orientation) =>
            aspect == Aspect && orientation == Orientation ? this : this with { Aspect = aspect, Orientation = orientation, Crop = null };

        /// <summary>Resim 90° döndürülünce (saat yönü ya da tersi) ayarları birlikte döndürür. Boyut, dönmeden öncekidir.</summary>
        public EditRecipe Rotated(bool clockwise, double width, double height)
        {
            Point Map(Point p) => clockwise ? new(height - p.Y, p.X) : new(p.Y, width - p.X);
            return this with
            {
                Corners = Corners is not { } c ? null : clockwise
                    ? new Quad(Map(c.BottomLeft), Map(c.TopLeft), Map(c.TopRight), Map(c.BottomRight))
                    : new Quad(Map(c.TopRight), Map(c.BottomRight), Map(c.BottomLeft), Map(c.TopLeft)),
                Crop = Crop is { } r ? new Rect(Map(r.TopLeft), Map(r.BottomRight)) : null,
                Orientation = Orientation switch
                {
                    PageOrientation.Portrait => PageOrientation.Landscape,
                    PageOrientation.Landscape => PageOrientation.Portrait,
                    _ => PageOrientation.Auto
                }
            };
        }

        public EditRecipe FlippedHorizontally(double width)
        {
            Point Map(Point p) => new(width - p.X, p.Y);
            return this with
            {
                Corners = Corners is { } c ? new Quad(Map(c.TopRight), Map(c.TopLeft), Map(c.BottomLeft), Map(c.BottomRight)) : null,
                Crop = Crop is { } r ? new Rect(Map(r.TopLeft), Map(r.BottomRight)) : null
            };
        }
    }

    /// <summary>Tarifi piksellere uygular. Önizleme, tek kayıt ve toplu kayıt aynı kodu kullanır; iş parçacığı güvenlidir.</summary>
    internal static class RecipeRenderer
    {
        public static BitmapSource Render(BitmapSource source, EditRecipe recipe)
        {
            BitmapSource result = source;
            if (recipe is { Perspective: true, Corners: { } corners })
            {
                result = ImageProcessor.PerspectiveCorrect(result, corners.ToArray(), recipe.RatioFor);
            }
            else if (recipe.Aspect != Aspect.Free)
            {
                Rect r = recipe.CropFor(source.PixelWidth, source.PixelHeight);
                int x = Math.Clamp((int)Math.Round(r.X), 0, source.PixelWidth - 1);
                int y = Math.Clamp((int)Math.Round(r.Y), 0, source.PixelHeight - 1);
                var area = new Int32Rect(x, y,
                    Math.Clamp((int)Math.Round(r.Width), 1, source.PixelWidth - x),
                    Math.Clamp((int)Math.Round(r.Height), 1, source.PixelHeight - y));
                if (area.Width != source.PixelWidth || area.Height != source.PixelHeight)
                    result = ImageProcessor.Crop(result, area);
            }
            // Beyazlatma geometriden sonra: masa ve arka plan, kağıt rengi tahminini bozmaz
            if (recipe.Whiten)
                result = ImageProcessor.EnhanceDocument(result);
            // Küçültme en sonda: beyazlatma tam çözünürlükte daha iyi sonuç verir
            return recipe.Scale == 1 ? result : ImageProcessor.Resize(result,
                Math.Max(1, (int)Math.Round(result.PixelWidth * recipe.Scale)),
                Math.Max(1, (int)Math.Round(result.PixelHeight * recipe.Scale)));
        }
    }
}
