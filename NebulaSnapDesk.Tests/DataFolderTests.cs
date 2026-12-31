using System.IO;
using System.Runtime.CompilerServices;
using Nebula.Common;
using Xunit;

namespace NebulaSnapDesk.Tests;

public sealed class DataFolderTests : IDisposable
{
    /// <summary>Testler kullanıcının gerçek ayarlarına dokunmaz.</summary>
    [ModuleInitializer]
    internal static void UseTestFolder() => Environment.SetEnvironmentVariable("NEBULA_DATA", Path.Combine(Path.GetTempPath(), "nebula-tests"));

    private readonly string temp = Directory.CreateTempSubdirectory("nebula").FullName;
    private string Root => Path.Combine(temp, "Nebula");
    private string Old => Path.Combine(temp, "old");
    public void Dispose() => Directory.Delete(temp, true);

    private void CreateOld()
    {
        Directory.CreateDirectory(Path.Combine(Old, "Data"));
        File.WriteAllText(Path.Combine(Old, "Data", "a.db"), "old");
    }

    [Fact]
    public void Old_data_is_moved()
    {
        CreateOld();
        string folder = DataFolder.Open(Root, "App", Old);
        Assert.Equal("old", File.ReadAllText(Path.Combine(folder, "Data", "a.db")));
        Assert.False(Directory.Exists(Old));
    }

    [Fact]
    public void New_data_is_never_overwritten()
    {
        CreateOld();
        Directory.CreateDirectory(Path.Combine(Root, "App"));
        Assert.Empty(Directory.GetFileSystemEntries(DataFolder.Open(Root, "App", Old)));
        Assert.True(Directory.Exists(Old));
    }

    [Fact]
    public void Data_in_use_is_copied()
    {
        CreateOld();
        using var open = File.Open(Path.Combine(Old, "Data", "a.db"), FileMode.Open, FileAccess.Read, FileShare.Read);
        string folder = DataFolder.Open(Root, "App", Old);
        Assert.Equal("old", File.ReadAllText(Path.Combine(folder, "Data", "a.db")));
    }

    [Fact]
    public void Locked_data_stays_in_the_old_folder()
    {
        CreateOld();
        using (File.Open(Path.Combine(Old, "Data", "a.db"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(Old, DataFolder.Open(Root, "App", Old));
        Assert.Equal(Path.Combine(Root, "App"), DataFolder.Open(Root, "App", Old));
    }

    [Fact] public void First_install_uses_the_new_folder() => Assert.Equal(Path.Combine(Root, "App"), DataFolder.Open(Root, "App", Old));
}
