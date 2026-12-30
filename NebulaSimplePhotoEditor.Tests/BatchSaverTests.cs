using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace NebulaSimplePhotoEditor.Tests;

public sealed class BatchSaverTests : IDisposable
{
    private static readonly SaveAllOptions Defaults = new(null, "_edited", SaveFormat.Same);
    private readonly string folder = Directory.CreateTempSubdirectory("nebula").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private static BitmapSource Bitmap(int w = 40, int h = 20)
    {
        var pixels = new byte[w * h * 4];
        Array.Fill<byte>(pixels, 200);
        BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
        b.Freeze();
        return b;
    }

    private ImageDocument Doc(string name)
    {
        string path = Path.Combine(folder, name);
        if (!File.Exists(path))
            ImageProcessor.Save(Bitmap(), path);
        return ImageDocument.FromFile(Bitmap(), path);
    }

    private static string[] Names(IEnumerable<ImageDocument> docs, SaveAllOptions options) =>
        BatchSaver.Plan(docs, options, docs).Select(j => Path.GetFileName(j.Path)).ToArray();

    [Theory]
    [InlineData("a.jpg", SaveFormat.Same, "a_edited.jpg")]
    [InlineData("a.TIF", SaveFormat.Same, "a_edited.tif")]
    [InlineData("a.webp", SaveFormat.Same, "a_edited.png")]
    [InlineData("a.ico", SaveFormat.Same, "a_edited.png")]
    [InlineData("a.png", SaveFormat.Jpeg, "a_edited.jpg")]
    [InlineData("a.jpg", SaveFormat.Png, "a_edited.png")]
    public void Name_and_extension(string source, object format, string expected) =>
        Assert.Equal([expected], Names([ImageDocument.FromFile(Bitmap(), Path.Combine(folder, source))], Defaults with { Format = (SaveFormat)format }));

    [Fact]
    public void Existing_files_and_names_in_the_same_batch_are_not_reused()
    {
        File.WriteAllText(Path.Combine(folder, "a_edited.png"), "başkasının");
        Assert.Equal(["a_edited (2).png", "a_edited (3).png"], Names([Doc("a.png"), Doc("a.webp")], Defaults));
    }

    [Fact]
    public void Empty_suffix_never_hits_the_original() =>
        Assert.Equal(["a (2).png"], Names([Doc("a.png")], Defaults with { Suffix = "" }));

    [Fact]
    public void Untitled_keeps_its_name_without_suffix()
    {
        var options = Defaults with { Folder = folder };
        Assert.Equal(["Snip 1_2.png"], Names([ImageDocument.Untitled(Bitmap(), "Snip 1:2")], options));
    }

    [Fact]
    public async Task Saves_the_rendered_result_and_marks_only_successes()
    {
        ImageDocument good = Doc("good.png"), bad = Doc("bad.png");
        foreach (ImageDocument d in new[] { good, bad })
            d.SetRecipe(new EditRecipe { Aspect = Aspect.Square });
        List<SaveJob> jobs = BatchSaver.Plan([good, bad], Defaults, [good, bad]);
        Directory.CreateDirectory(jobs[1].Path);        // hedef adında klasör: yazılamaz

        SaveSummary summary = await BatchSaver.RunAsync(jobs, null, default);
        Assert.Equal([good], summary.Saved.Select(j => j.Document));
        Assert.Equal([bad], summary.Failed.Select(f => f.Job.Document));
        Assert.False(summary.Cancelled);
        BitmapSource written = ImageProcessor.Load(jobs[0].Path);
        Assert.Equal((20, 20), (written.PixelWidth, written.PixelHeight));
        Assert.Empty(Directory.GetFiles(folder, "*.tmp"));
        Assert.Equal(40, ImageProcessor.Load(good.FilePath!).PixelWidth);      // özgün dosya değişmedi
    }

    [Fact]
    public async Task Saving_again_with_the_same_options_updates_the_same_file()
    {
        ImageDocument doc = Doc("a.png");
        doc.SetRecipe(new EditRecipe { Aspect = Aspect.Square });
        SaveJob first = BatchSaver.Plan([doc], Defaults, [doc])[0];
        await BatchSaver.RunAsync([first], null, default);
        doc.MarkExported(first.Path, Defaults, false);
        Assert.False(doc.IsDirty);

        doc.SetRecipe(new EditRecipe { Aspect = Aspect.R4x3 });
        SaveJob second = BatchSaver.Plan([doc], Defaults, [doc])[0];
        Assert.Equal(first.Path, second.Path);
        await BatchSaver.RunAsync([second], null, default);
        Assert.Equal(27, ImageProcessor.Load(second.Path).PixelWidth);
        Assert.NotEqual(first.Path, BatchSaver.Plan([doc], Defaults with { Format = SaveFormat.Jpeg }, [doc])[0].Path);
    }

    [Fact]
    public async Task Overwrite_replaces_single_page_files_but_protects_multi_page_ones()
    {
        string multi = Path.Combine(folder, "pages.tif");
        var encoder = new TiffBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Bitmap()));
        encoder.Frames.Add(BitmapFrame.Create(Bitmap()));
        using (FileStream s = File.Create(multi))
            encoder.Save(s);
        ImageDocument one = Doc("one.png"), many = ImageDocument.FromFile(Bitmap(), multi);
        foreach (ImageDocument d in new[] { one, many })
            d.SetRecipe(new EditRecipe { Aspect = Aspect.Square });

        List<SaveJob> jobs = BatchSaver.Plan([one, many], Defaults with { Overwrite = true }, [one, many]);
        Assert.Equal([true, false], jobs.Select(j => j.ReplacesOriginal));
        Assert.Equal("pages_edited.tif", Path.GetFileName(jobs[1].Path));
        Assert.Empty((await BatchSaver.RunAsync(jobs, null, default)).Failed);
        Assert.Equal(20, ImageProcessor.Load(one.FilePath!).PixelWidth);
        Assert.False(BatchSaver.CanOverwrite(multi));       // hâlâ iki sayfa
    }

    [Fact]
    public async Task Cancelled_before_start_writes_nothing()
    {
        ImageDocument doc = Doc("a.png");
        List<SaveJob> jobs = BatchSaver.Plan([doc], Defaults, [doc]);
        SaveSummary summary = await BatchSaver.RunAsync(jobs, null, new CancellationToken(canceled: true));
        Assert.True(summary.Cancelled);
        Assert.Empty(summary.Saved);
        Assert.False(File.Exists(jobs[0].Path));
    }
}
