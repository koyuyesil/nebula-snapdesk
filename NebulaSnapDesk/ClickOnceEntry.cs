using Microsoft.Win32;

namespace Nebula.Common;

/// <summary>
/// ClickOnce lists every app with the same Windows icon in "Installed apps". This puts the app's own icon there.
/// The same file is used in all Nebula apps.
/// </summary>
internal static class ClickOnceEntry
{
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>Runs at every start, because each update is installed in a new folder.</summary>
    public static void RefreshIcon(string productName) => RefreshIcon(productName, Environment.ProcessPath);

    internal static void RefreshIcon(string productName, string? exe)
    {
        // Only the copy that ClickOnce installed may change the entry; a build started from Visual Studio may not.
        if (exe is null || !exe.Contains(@"\Apps\2.0\", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(UninstallKey);
            foreach (var name in root?.GetSubKeyNames() ?? [])
            {
                using var entry = root!.OpenSubKey(name);
                if (entry?.GetValue("DisplayName") as string != productName) continue;
                if (entry.GetValue("UninstallString") is not string uninstall || !uninstall.Contains("dfshim", StringComparison.OrdinalIgnoreCase)) continue;
                if (entry.GetValue("DisplayIcon") as string == exe) continue;
                using var writable = root.OpenSubKey(name, writable: true);
                writable?.SetValue("DisplayIcon", exe);
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            // Only the icon in the list stays the old one.
        }
    }
}
