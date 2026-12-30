using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace NebulaSimplePhotoEditor.Tests;

public class PixelSourceTests
{
    /// <summary>Alfa dahil her pikseli farklı resim.</summary>
    private static BitmapSource Noise(int w = 31, int h = 17)
    {
        var px = new byte[w * h * 4];
        new Random(5).NextBytes(px);
        BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }

    private static byte[] Px(BitmapSource b)
    {
        var px = new byte[b.PixelWidth * b.PixelHeight * 4];
        b.CopyPixels(px, b.PixelWidth * 4, 0);
        return px;
    }

    [Fact]
    public void Released_pixels_come_back_unchanged()
    {
        byte[] expected = Px(Noise());
        PixelSource source = PixelSource.From(Noise());
        source.Release();
        Assert.False(source.IsLoaded);
        BitmapSource again = source.Get();
        Assert.Equal(expected, Px(again));
        Assert.Equal((96.0, 96.0), (again.DpiX, again.DpiY));
    }

    [Fact]
    public void Result_is_rebuilt_even_if_its_source_was_released()
    {
        PixelSource source = PixelSource.From(Noise());
        PixelSource turned = source.Derive(b => ImageProcessor.Rotate(b, 90));
        byte[] expected = Px(turned.Get());
        turned.Release();
        source.Release();
        GC.Collect();
        Assert.Equal(expected, Px(turned.Get()));
    }

    [Fact]
    public void Original_survives_overwriting_the_file()
    {
        string path = Path.Combine(Directory.CreateTempSubdirectory("nebula").FullName, "a.png");
        ImageProcessor.Save(Noise(), path);
        ImageDocument doc = ImageDocument.Open(path);
        ImageProcessor.Save(Noise(5, 5), path);
        doc.Pixels.Release();
        Assert.Equal(Px(Noise()), Px(doc.Current));
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }

    [Fact]
    public void Rotating_a_document_is_lazy_and_undoable()
    {
        var doc = ImageDocument.FromFile(Noise(), @"C:\x\a.png");
        byte[] original = Px(doc.Current);
        doc.Rotate(clockwise: true);
        Assert.False(doc.Pixels.IsLoaded);
        Assert.Equal((17, 31), (doc.PixelWidth, doc.PixelHeight));
        Assert.Equal((17, 31), (doc.Thumbnail.PixelWidth, doc.Thumbnail.PixelHeight));
        Assert.False(doc.Pixels.IsLoaded);
        Assert.Equal((17, 31), (doc.Current.PixelWidth, doc.Current.PixelHeight));
        doc.Rotate(clockwise: false);
        Assert.Equal(original, Px(doc.Current));
        Assert.True(doc.Undo() && doc.Undo());
        Assert.False(doc.IsDirty);
    }

    [Fact]
    public void Scale_is_applied_last()
    {
        var recipe = new EditRecipe { Aspect = Aspect.Square, Scale = 0.5 };
        Assert.False(recipe.IsEmpty);
        BitmapSource result = RecipeRenderer.Render(Noise(40, 20), recipe);
        Assert.Equal((10, 10), (result.PixelWidth, result.PixelHeight));
        Assert.Equal(0.5, recipe.Rotated(true, 40, 20).Scale);
    }

    [Fact]
    public void Least_recently_used_pixels_are_released_over_budget()
    {
        var pixels = new byte[4096 * 4096 * 4];     // 64 MB
        PixelSource Big() => PixelSource.From(ImageProcessor.ToBgra32(BitmapSource.Create(4096, 4096, 96, 96, PixelFormats.Bgra32, null, pixels, 4096 * 4)));
        PixelSource[] all = Enumerable.Range(0, (int)(PixelCache.Budget >> 26) + 2).Select(_ => Big()).ToArray();
        Assert.True(SpinWait.SpinUntil(() => !all[0].IsLoaded && !all[1].IsLoaded, 20_000));
        Assert.True(all[^1].IsLoaded);
        Assert.Equal(4096, all[0].Get().PixelWidth);
    }
}
