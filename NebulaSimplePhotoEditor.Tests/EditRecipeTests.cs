using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace NebulaSimplePhotoEditor.Tests;

public class EditRecipeTests
{
    private const double A4 = 297.0 / 210;

    /// <summary>Koyu zemin üzerinde verilen çokgen biçiminde parlak kağıt.</summary>
    private static BitmapSource Photo(int w, int h, params Point[] paper)
    {
        var figure = new PathFigure(paper[0], paper.Skip(1).Select(p => new LineSegment(p, false)), true);
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(50, 45, 40)), null, new Rect(0, 0, w, h));
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(225, 215, 190)), null, new PathGeometry([figure]));
        }
        var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        return ImageProcessor.ToBgra32(target);
    }

    private static readonly Point[] Paper = [new(150, 80), new(620, 110), new(660, 900), new(100, 870)];

    [Theory]
    [InlineData(PageOrientation.Auto, 100, 200, 1 / A4)]
    [InlineData(PageOrientation.Auto, 200, 100, A4)]
    [InlineData(PageOrientation.Landscape, 100, 200, A4)]
    [InlineData(PageOrientation.Portrait, 200, 100, 1 / A4)]
    public void Ratio_follows_orientation(object orientation, double w, double h, double expected) =>
        Assert.Equal(expected, new EditRecipe { Aspect = Aspect.A4, Orientation = (PageOrientation)orientation }.RatioFor(w, h)!.Value, 6);

    [Fact]
    public void Crop_is_centered_and_has_the_ratio()
    {
        Rect r = new EditRecipe { Aspect = Aspect.Square }.CropFor(300, 100);
        Assert.Equal(new Rect(100, 0, 100, 100), r);
    }

    [Fact]
    public void Changing_aspect_drops_the_moved_crop_but_keeps_user_corners()
    {
        var recipe = new EditRecipe { Aspect = Aspect.A4, Crop = new Rect(1, 1, 5, 5), Corners = Quad.From(Paper), CornerSource = CornerSource.User };
        EditRecipe changed = recipe.WithAspect(Aspect.Square, PageOrientation.Auto);
        Assert.Null(changed.Crop);
        Assert.Equal(recipe.Corners, changed.Corners);
        Assert.Same(recipe, recipe.WithAspect(Aspect.A4, PageOrientation.Auto));
    }

    [Fact]
    public void Rotating_four_times_or_back_and_forth_returns_the_same_recipe()
    {
        var recipe = new EditRecipe
        {
            Aspect = Aspect.A4, Orientation = PageOrientation.Portrait, Corners = Quad.From(Paper), Crop = new Rect(10, 20, 100, 200)
        };
        EditRecipe r = recipe;
        double w = 800, h = 1000;
        for (int i = 0; i < 4; i++)
        {
            r = r.Rotated(true, w, h);
            (w, h) = (h, w);
        }
        Assert.Equal(recipe, r);
        Assert.Equal(recipe, recipe.Rotated(true, 800, 1000).Rotated(false, 1000, 800));
        Assert.Equal(recipe, recipe.FlippedHorizontally(800).FlippedHorizontally(800));
    }

    [Fact]
    public void Rotated_corners_stay_in_order()
    {
        Quad q = new EditRecipe { Corners = Quad.From(new Rect(10, 20, 100, 50)) }.Rotated(true, 200, 100).Corners!.Value;
        Assert.Equal(new Point(30, 10), q.TopLeft);
        Assert.Equal(new Point(80, 110), q.BottomRight);
        Assert.Equal(q.ToArray(), ImageProcessor.OrderCorners(q.ToArray()));
    }

    [Fact]
    public void Perspective_with_A4_gives_an_A4_page_without_losing_resolution()
    {
        BitmapSource photo = Photo(800, 1000, Paper);
        var recipe = new EditRecipe { Perspective = true, Aspect = Aspect.A4, Corners = Quad.From(Paper), CornerSource = CornerSource.User };
        BitmapSource page = RecipeRenderer.Render(photo, recipe);
        Assert.Equal(1 / A4, (double)page.PixelWidth / page.PixelHeight, 2);
        Assert.True(page.PixelWidth >= 560 && page.PixelHeight >= 790);
    }

    [Fact]
    public void Whitening_runs_after_the_page_is_cut_out()
    {
        BitmapSource page = RecipeRenderer.Render(Photo(800, 1000, Paper),
            new EditRecipe { Perspective = true, Whiten = true, Corners = Quad.From(Paper), CornerSource = CornerSource.User });
        var pixel = new byte[4];
        foreach (var (x, y) in new[] { (5, 5), (page.PixelWidth - 6, page.PixelHeight - 6), (page.PixelWidth / 2, page.PixelHeight / 2) })
        {
            page.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
            Assert.All(pixel, v => Assert.True(v > 245, $"{x},{y}: {string.Join(",", pixel)}"));
        }
    }

    [Fact]
    public void Clear_page_is_detected_with_confidence()
    {
        var doc = ImageDocument.FromFile(Photo(800, 1000, Paper), @"C:\x\a.png");
        EditRecipe r = doc.WithDetectedCorners(new EditRecipe { Perspective = true });
        Assert.Equal(CornerSource.Detected, r.CornerSource);
        Assert.False(r.NeedsReview);
        foreach (var (found, real) in r.Corners!.Value.ToArray().Zip(Paper))
            Assert.True((found - real).Length < 16, $"{found} / {real}");
    }

    [Fact]
    public void Shape_that_is_not_a_page_needs_review()
    {
        // Artı işareti: uç noktaları dörtgen verir ama alanı dolmaz / taşar
        Point[] cross = [new(300, 100), new(500, 100), new(500, 400), new(750, 400), new(750, 600), new(500, 600),
            new(500, 900), new(300, 900), new(300, 600), new(50, 600), new(50, 400), new(300, 400)];
        var doc = ImageDocument.FromFile(Photo(800, 1000, cross), @"C:\x\a.png");
        Assert.True(doc.WithDetectedCorners(new EditRecipe { Perspective = true }).NeedsReview);
    }

    [Fact]
    public void Page_running_out_of_the_frame_needs_review()
    {
        var doc = ImageDocument.FromFile(Photo(800, 1000, new(0, 100), new(700, 100), new(700, 900), new(0, 900)), @"C:\x\a.png");
        EditRecipe r = doc.WithDetectedCorners(new EditRecipe { Perspective = true });
        Assert.Equal(CornerSource.Uncertain, r.CornerSource);
        Assert.NotNull(r.Corners);
    }

    [Fact]
    public void Missing_corners_need_review_until_confirmed_and_fall_back_to_a_crop()
    {
        var doc = ImageDocument.FromFile(Photo(300, 200, new(0, 0), new(300, 0), new(300, 200), new(0, 200)), @"C:\x\a.png");
        EditRecipe r = doc.WithDetectedCorners(new EditRecipe { Perspective = true, Aspect = Aspect.Square });
        Assert.Equal(CornerSource.None, r.CornerSource);
        Assert.True(r.NeedsReview);
        Assert.False((r with { Confirmed = true }).NeedsReview);
        BitmapSource result = RecipeRenderer.Render(doc.Current, r);
        Assert.Equal((200, 200), (result.PixelWidth, result.PixelHeight));
    }

    [Fact]
    public void User_corners_survive_detection()
    {
        var doc = ImageDocument.FromFile(Photo(800, 1000, Paper), @"C:\x\a.png");
        var mine = new EditRecipe { Perspective = true, Corners = Quad.From(new Rect(1, 2, 30, 40)), CornerSource = CornerSource.User };
        Assert.Same(mine, doc.WithDetectedCorners(mine));
    }

    [Fact]
    public void Recipe_changes_are_undoable_and_make_the_document_dirty()
    {
        var doc = ImageDocument.FromFile(Photo(40, 40, new(5, 5), new(35, 5), new(35, 35), new(5, 35)), @"C:\x\a.png");
        doc.SetRecipe(new EditRecipe());
        Assert.False(doc.CanUndo);
        doc.SetRecipe(new EditRecipe { Whiten = true });
        Assert.True(doc.IsDirty);
        doc.MarkSaved(@"C:\x\out.png");
        Assert.False(doc.IsDirty);
        Assert.Equal(@"C:\x\a.png", doc.FilePath);      // kaynağa bağlı kalır
        doc.Undo();
        Assert.True(doc.Recipe.IsEmpty);
        Assert.True(doc.IsDirty);
    }
}
