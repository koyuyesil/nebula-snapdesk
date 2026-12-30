using System.IO;
using Xunit;

namespace NebulaSnapDesk.Tests;

public sealed class AppSettingsTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("nebula-snapdesk").FullName;
    private string Old => Path.Combine(root, "NebulaSimplePhotoEditor", "settings.json");
    private string New => Path.Combine(root, "NebulaSnapDesk", "settings.json");

    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void Settings_of_the_old_name_are_copied_once_and_kept()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Old)!);
        File.WriteAllText(Old, "old");
        AppSettings.ImportOld(root);
        Assert.Equal("old", File.ReadAllText(New));
        Assert.True(File.Exists(Old));

        File.WriteAllText(New, "new");
        AppSettings.ImportOld(root);
        Assert.Equal("new", File.ReadAllText(New));
    }

    [Fact]
    public void Nothing_is_created_without_old_settings()
    {
        Assert.Equal(Path.GetDirectoryName(New), AppSettings.ImportOld(root));
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }
}
