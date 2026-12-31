using Microsoft.Win32;

namespace NebulaSnapDesk
{
    /// <summary>
    /// Windows açılışında başlatma (HKCU\...\Run). Açılışta uygulama pencere göstermeden tepside başlar.
    /// </summary>
    internal static class AutoStart
    {
        public const string TrayArgument = "--tray";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "NebulaSnapDesk";

        private static string Command => $"\"{Environment.ProcessPath}\" {TrayArgument}";

        public static bool IsEnabled
        {
            get
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
                key.SetValue(ValueName, Command);
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        /// <summary>ClickOnce her güncellemeyi yeni klasöre kurar; kayıttaki yol onu izler. Geliştirme kopyası kayda dokunmaz.</summary>
        public static void RefreshPath()
        {
            if (Environment.ProcessPath?.Contains(@"\Apps\2.0\", StringComparison.OrdinalIgnoreCase) != true) return;
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                if (key?.GetValue(ValueName) is string value && value != Command)
                    key.SetValue(ValueName, Command);
            }
            catch
            {
                // Kayıt defterine yazılamıyorsa mevcut kayıt kalır.
            }
        }
    }
}
