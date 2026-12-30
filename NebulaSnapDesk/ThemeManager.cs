using NebulaSnapDesk.Localization;
using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;

namespace NebulaSnapDesk
{
    internal enum AppTheme { System, Light, Dark }

    internal enum FrameMode { Glass, Transparent, Solid, Black }

    /// <summary>Kalıcı görünüm ayarları (%AppData%\NebulaSnapDesk\settings.json).</summary>
    internal sealed class AppSettings
    {
        public AppTheme Theme { get; set; } = AppTheme.System;
        public FrameMode Frame { get; set; } = FrameMode.Glass;

        /// <summary>Arayüz dili (<see cref="Loc.Languages"/>); varsayılan İngilizce.</summary>
        public string Language { get; set; } = Loc.DefaultLanguage;

        /// <summary>Tümünü kaydet: son seçilen klasör (null: resmin kendi klasörü), ad eki (null: dilin varsayılanı) ve biçim.</summary>
        public string? SaveAllFolder { get; set; }
        public string? SaveAllSuffix { get; set; }
        public SaveFormat SaveAllFormat { get; set; } = SaveFormat.Same;

        /// <summary>Buzlu cam / şeffaf çerçevede saydamlık yüzdesi (0 = opak, 90 = neredeyse görünmez).</summary>
        public int Transparency { get; set; } = 45;

        /// <summary>Pencere kapatılınca uygulama sistem tepsisinde çalışmaya devam etsin.</summary>
        public bool CloseToTray { get; set; } = true;

        /// <summary>Tepsiye gizlenme bilgisi bir kez gösterildi mi?</summary>
        public bool TrayHintShown { get; set; }

        /// <summary>Son kullanılan ekran alıntısı modu (tepsi tıklaması ve Ctrl+PrtSc bunu kullanır).</summary>
        public SnipMode SnipMode { get; set; } = SnipMode.Rectangle;

        /// <summary>NEBULA_DATA ortam değişkeni denemelerin kullanıcı ayarlarına dokunmamasını sağlar.</summary>
        private static readonly string FilePath = Path.Combine(
            Environment.GetEnvironmentVariable("NEBULA_DATA") ??
            ImportOld(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)), "settings.json");

        /// <summary>
        /// Uygulamanın adı değişti: yeni ayar dosyası yoksa eskisi kopyalanır. Eski sürüm hâlâ kurulu
        /// olabileceği için eski dosya yerinde kalır.
        /// </summary>
        internal static string ImportOld(string root)
        {
            string folder = Path.Combine(root, "NebulaSnapDesk");
            string old = Path.Combine(root, "NebulaSimplePhotoEditor", "settings.json"), current = Path.Combine(folder, "settings.json");
            try
            {
                if (File.Exists(old) && !File.Exists(current))
                {
                    Directory.CreateDirectory(folder);
                    File.Copy(old, current);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Aktarılamazsa varsayılan ayarlarla açılır.
            }
            return folder;
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath) &&
                    JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) is { } loaded)
                {
                    loaded.Language = Loc.Normalize(loaded.Language);
                    loaded.Transparency = Math.Clamp(loaded.Transparency, 0, 90);
                    return loaded;
                }
            }
            catch
            {
                // Bozuk ya da okunamayan ayar dosyası: varsayılanlarla devam et.
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
            }
            catch
            {
                // Ayar kaydedilemezse uygulama çalışmaya devam eder.
            }
        }
    }

    /// <summary>Uygulama kaynaklarındaki tema fırçalarını ayarlara göre değiştirir.</summary>
    internal static class ThemeManager
    {
        /// <summary>Windows "uygulama modu" açık mı? (Ayarlar › Kişiselleştirme › Renkler)</summary>
        public static bool SystemUsesLightTheme()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Windows vurgu rengi (Ayarlar › Kişiselleştirme › Renkler); okunamazsa mavi. Diğer Nebula uygulamalarıyla (WinUI)
        /// aynı ton kullanılır: açık temada bir koyusu, koyu temada iki açığı.
        /// </summary>
        public static Color SystemAccentColor(bool light)
        {
            try
            {
                using (RegistryKey? palette = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    // Sekiz RGBA renk: açık 3, 2, 1, vurgu, koyu 1, 2, 3 ve ek renk
                    if (palette?.GetValue("AccentPalette") is byte[] { Length: >= 32 } colors)
                    {
                        int i = (light ? 4 : 1) * 4;
                        return Color.FromRgb(colors[i], colors[i + 1], colors[i + 2]);
                    }
                }
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
                if (key?.GetValue("AccentColor") is int abgr)
                    return Color.FromRgb((byte)abgr, (byte)(abgr >> 8), (byte)(abgr >> 16));
                if (key?.GetValue("ColorizationColor") is int argb)
                    return Color.FromRgb((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
            }
            catch
            {
                // Varsayılana düş.
            }
            return Color.FromRgb(0x3D, 0x8B, 0xFD);
        }

        /// <summary>Tam ekranda buzlu cam / şeffaf çerçeve opak olur.</summary>
        public static FrameMode EffectiveFrame(AppSettings settings, bool maximized) =>
            maximized && settings.Frame is FrameMode.Glass or FrameMode.Transparent
                ? FrameMode.Solid
                : settings.Frame;

        public static bool IsLight(AppSettings settings) => settings.Theme switch
        {
            AppTheme.Light => true,
            AppTheme.Dark => false,
            _ => SystemUsesLightTheme()
        };

        /// <summary>Temayı uygular; çerçevenin opaklığını (0-1) döner.</summary>
        public static double Apply(AppSettings settings, bool maximized)
        {
            bool light = IsLight(settings);
            bool system = settings.Theme == AppTheme.System;
            Color accent = SystemAccentColor(light);

            // Çerçeve ve resim sahnesi
            Color frame = light ? Rgb(0xF3, 0xF3, 0xF5) : Rgb(0x16, 0x16, 0x18);
            Color stage = light ? Rgb(0xE4, 0xE4, 0xE8) : Rgb(0x0D, 0x0D, 0x0F);
            double frameAlpha = 1, stageAlpha = 1;
            switch (EffectiveFrame(settings, maximized))
            {
                case FrameMode.Black:
                    frame = stage = Colors.Black;
                    break;
                case FrameMode.Glass:
                    // Buzlu cam: arkadaki bulanıklığın üstüne tema tonu. Açık temada beyazımsı, koyuda siyaha yakın;
                    // Sistem temasında Windows vurgu rengiyle renklendirilir.
                    frame = light ? Rgb(0xF6, 0xF6, 0xF8) : Rgb(0x0A, 0x0A, 0x0C);
                    if (system)
                        frame = Mix(frame, accent, light ? 0.30 : 0.40);
                    stage = frame;
                    frameAlpha = 1 - settings.Transparency / 100.0;
                    stageAlpha = frameAlpha * 0.5;
                    break;
                case FrameMode.Transparent:
                    frameAlpha = 1 - settings.Transparency / 100.0;
                    // Sahne çerçevenin üstüne çizildiği için daha az örtücü; resmin etrafı daha şeffaf görünür
                    stageAlpha = frameAlpha * 0.5;
                    break;
            }
            // Tamamen saydam pikseller fare tıklamalarını kaçırır; en az 1/255 bırak
            Set("FrameBackground", WithAlpha(frame, Math.Max(frameAlpha, 0.01)));
            Set("StageBackground", WithAlpha(stage, stageAlpha));

            // Araç çubukları ve metinler
            if (light)
            {
                Set("ChromeBackground", Argb(0xF0, 0xFB, 0xFB, 0xFC));
                Set("ChromeBorder", Argb(0x1F, 0, 0, 0));
                Set("ChromeForeground", Rgb(0x1B, 0x1B, 0x1F));
                Set("ChromeSecondary", Argb(0xA6, 0, 0, 0));
                Set("ChromeMuted", Argb(0x80, 0, 0, 0));
                Set("ChromeHover", Argb(0x14, 0, 0, 0));
                Set("ChromePressed", Argb(0x26, 0, 0, 0));
                Set("SeparatorBrush", Argb(0x1F, 0, 0, 0));
                Set("InputBackground", Argb(0x0D, 0, 0, 0));
                Set("InputBorder", Argb(0x33, 0, 0, 0));
                Set("AccentBrush", accent);
                Set("WarningBrush", Rgb(0xB4, 0x5F, 0x06));
            }
            else
            {
                Set("ChromeBackground", Argb(0xE6, 0x1F, 0x20, 0x23));
                Set("ChromeBorder", Argb(0x30, 0xFF, 0xFF, 0xFF));
                Set("ChromeForeground", Rgb(0xF2, 0xF2, 0xF2));
                Set("ChromeSecondary", Argb(0xB3, 0xFF, 0xFF, 0xFF));
                Set("ChromeMuted", Argb(0x66, 0xFF, 0xFF, 0xFF));
                Set("ChromeHover", Argb(0x24, 0xFF, 0xFF, 0xFF));
                Set("ChromePressed", Argb(0x40, 0xFF, 0xFF, 0xFF));
                Set("SeparatorBrush", Argb(0x30, 0xFF, 0xFF, 0xFF));
                Set("InputBackground", Argb(0x26, 0xFF, 0xFF, 0xFF));
                Set("InputBorder", Argb(0x40, 0xFF, 0xFF, 0xFF));
                Set("AccentBrush", accent);
                Set("WarningBrush", Rgb(0xFF, 0xB9, 0x00));
            }
            // Vurgu rengi üzerindeki yazı: açık vurguda siyah, koyuda beyaz
            Set("OnAccentBrush", 0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B > 150 ? Colors.Black : Colors.White);
            return frameAlpha;
        }

        private static void Set(string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }

        private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

        private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
        private static Color Argb(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);
        private static Color WithAlpha(Color c, double alpha) =>
            Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);
    }
}
