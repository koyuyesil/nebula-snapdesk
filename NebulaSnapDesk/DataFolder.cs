using System.IO;

namespace Nebula.Common;

/// <summary>
/// User data lives in %LOCALAPPDATA%\Nebula\app. ClickOnce deletes its own data folder when the app is removed, so it is not used.
/// The same file is used in all Nebula apps.
/// </summary>
internal static class DataFolder
{
    /// <param name="oldFolder">Where earlier versions kept the data; moved on the first start.</param>
    public static string Open(string app, string oldFolder) =>
        Open(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nebula"), app, oldFolder);

    internal static string Open(string root, string app, string oldFolder)
    {
        var folder = Path.Combine(root, app);
        if (Directory.Exists(folder) || !Directory.Exists(oldFolder)) return folder;
        try
        {
            Directory.CreateDirectory(root);
            try { Directory.Move(oldFolder, folder); }
            catch (IOException) { Copy(oldFolder, folder); } // A file is in use, or the old folder is on another drive.
            return folder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return oldFolder; // Tried again at the next start.
        }
    }

    /// <summary>The new folder appears only when it is complete.</summary>
    private static void Copy(string from, string to)
    {
        var temp = to + ".new";
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        Directory.Move(temp, to);
    }
}
