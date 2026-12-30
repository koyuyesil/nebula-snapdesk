using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace NebulaSimplePhotoEditor.Tests;

public class EnhanceTests
{
    private const int W = 600, H = 800;

    /// <summary>Sarımsı, sağ alta doğru kararan sayfa; her noktanın mürekkebi verilen işlevden gelir (null: kağıt).</summary>
    private static Func<int, int, Color> Enhance(Func<int, int, Color?> ink, Func<int, int, double>? light = null)
    {
        var px = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                Color c = ink(x, y) ?? Color.FromRgb(245, 238, 215);
                double l = light?.Invoke(x, y) ?? 1 - 0.3 * x / W * y / H;
                int i = (y * W + x) * 4;
                (px[i], px[i + 1], px[i + 2], px[i + 3]) = ((byte)(c.B * l), (byte)(c.G * l), (byte)(c.R * l), 255);
            }
        }
        BitmapSource result = ImageProcessor.EnhanceDocument(BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, px, W * 4));
        var output = new byte[px.Length];
        result.CopyPixels(output, W * 4, 0);
        return (x, y) =>
        {
            int i = (y * W + x) * 4;
            return Color.FromRgb(output[i + 2], output[i + 1], output[i]);
        };
    }

    private static bool IsText(int x, int y) => y > 300 && y % 24 < 3 && x is > 60 and < 540 && x % 12 < 8;

    private static bool IsWhite(Color c) => c.R > 250 && c.G > 250 && c.B > 250;

    [Theory]
    [InlineData(32, 80, 140)]       // koyu mavi başlık bandı
    [InlineData(20, 20, 24)]        // siyah
    [InlineData(150, 40, 40)]       // kırmızı
    [InlineData(250, 225, 120)]     // açık sarı
    public void Wide_colored_area_keeps_an_even_color(byte r, byte g, byte b)
    {
        Color band = Color.FromRgb(r, g, b);
        var at = Enhance((x, y) => x is > 40 and < 560 && y is > 60 and < 220 ? band : IsText(x, y) ? Colors.Black : null);
        Color[] inside = [at(60, 80), at(300, 80), at(300, 140), at(540, 140), at(60, 200), at(540, 200)];
        foreach (Func<Color, byte> channel in new Func<Color, byte>[] { c => c.R, c => c.G, c => c.B })
            Assert.InRange(inside.Max(channel) - inside.Min(channel), 0, 20);
        Assert.InRange(inside[2].R, r * 0.8, r * 1.35 + 8);
        Assert.InRange(inside[2].B, b * 0.8, b * 1.5 + 8);
        Assert.True(IsWhite(at(300, 260)) && IsWhite(at(580, 780)));
        Assert.True(at(303, 360).G < 60);
    }

    [Fact]
    public void Band_has_the_same_color_around_its_white_title()
    {
        // Solda harf gibi kağıt renginde çizgiler, sağda düz bant
        var at = Enhance((x, y) => x is <= 40 or >= 560 || y is <= 60 or >= 220 ? null
            : x < 240 && y is > 100 and < 180 && x % 24 < 6 ? null : (Color?)Color.FromRgb(32, 80, 140));
        Color title = at(136, 140), plain = at(420, 140);
        Assert.InRange(title.B - plain.B, -25, 25);
        Assert.InRange(title.G - plain.G, -25, 25);
        Assert.True(IsWhite(at(123, 140)));
    }

    [Fact]
    public void Sharp_shadow_is_still_removed()
    {
        var at = Enhance((x, y) => IsText(x, y) ? Colors.Black : null, (x, _) => x < 300 ? 1 : 0.6);
        Assert.True(IsWhite(at(100, 250)) && IsWhite(at(500, 250)) && IsWhite(at(500, 700)));
    }

    [Fact]
    public void Page_split_by_a_dark_band_is_white_on_both_sides()
    {
        var at = Enhance((_, y) => y is > 350 and < 450 ? Color.FromRgb(20, 40, 90) : null);
        Assert.True(IsWhite(at(300, 100)) && IsWhite(at(300, 700)));
        Assert.True(at(300, 400).B < 150);
    }
}
