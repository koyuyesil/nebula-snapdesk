using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace NebulaSimplePhotoEditor.Tests;

public class ImageDocumentTests
{
    private static BitmapSource Bitmap()
    {
        BitmapSource b = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
        b.Freeze();
        return b;
    }

    [Fact]
    public void Undo_back_to_the_saved_version_is_clean()
    {
        BitmapSource original = Bitmap(), edited = Bitmap();
        var doc = ImageDocument.FromFile(original, @"C:\x\a.png");
        Assert.False(doc.IsDirty);
        doc.Apply(edited);
        Assert.True(doc.IsDirty);
        Assert.True(doc.Undo());
        Assert.Same(original, doc.Current);
        Assert.False(doc.IsDirty);
        Assert.False(doc.Undo());
        Assert.True(doc.Redo());
        Assert.Same(edited, doc.Current);
        Assert.True(doc.IsDirty);
    }

    [Fact]
    public void New_edit_clears_redo()
    {
        var doc = ImageDocument.FromFile(Bitmap(), @"C:\x\a.png");
        doc.Apply(Bitmap());
        doc.Undo();
        doc.Apply(Bitmap());
        Assert.False(doc.CanRedo);
    }

    [Fact]
    public void History_is_limited()
    {
        var doc = ImageDocument.FromFile(Bitmap(), @"C:\x\a.png");
        for (int i = 0; i < ImageDocument.MaxHistory + 5; i++)
            doc.Apply(Bitmap());
        int steps = 0;
        while (doc.Undo())
            steps++;
        Assert.Equal(ImageDocument.MaxHistory, steps);
        Assert.True(doc.IsDirty);       // özgün sürüm geçmişten düştü
    }

    [Fact]
    public void Untitled_is_dirty_until_saved()
    {
        var doc = ImageDocument.Untitled(Bitmap(), "Screenshot 1");
        Assert.True(doc.IsDirty);
        Assert.Equal("Screenshot 1", doc.DisplayName);
        doc.MarkSaved(@"C:\x\b.png");
        Assert.False(doc.IsDirty);
        Assert.Equal("b.png", doc.DisplayName);
    }

    [Fact]
    public void Editing_notifies_the_tab_and_resets_view_and_thumbnail()
    {
        var doc = ImageDocument.FromFile(Bitmap(), @"C:\x\a.png");
        doc.View = (2, default);
        BitmapSource before = doc.Thumbnail;
        Assert.Same(before, doc.Thumbnail);
        Assert.True(before.IsFrozen);
        int notified = 0;
        doc.PropertyChanged += (_, _) => notified++;
        doc.Apply(Bitmap());
        Assert.Equal(1, notified);
        Assert.Null(doc.View);
        Assert.NotSame(before, doc.Thumbnail);
    }

    [Fact]
    public void Folder_navigation_wraps_around()
    {
        DirectoryInfo dir = Directory.CreateTempSubdirectory("nebula");
        try
        {
            foreach (string name in new[] { "b.png", "a.png", "c.jpg", "note.txt" })
                File.WriteAllText(Path.Combine(dir.FullName, name), "");
            var doc = ImageDocument.FromFile(Bitmap(), Path.Combine(dir.FullName, "a.png"));
            doc.LoadFolder();
            Assert.Equal(3, doc.FolderFiles.Count);
            Assert.Equal(0, doc.FolderIndex);
            Assert.EndsWith("c.jpg", doc.MoveInFolder(-1));
            Assert.EndsWith("a.png", doc.MoveInFolder(1));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
