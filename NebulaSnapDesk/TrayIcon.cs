using NebulaSnapDesk.Localization;
using System.Windows;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace NebulaSnapDesk
{
    /// <summary>
    /// Sistem tepsisi simgesi. Sol tık: son kullanılan modda ekran alıntısı; sağ tık: temaya uygun <see cref="TrayMenu"/>.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly Forms.NotifyIcon notifyIcon;
        private readonly Drawing.Icon icon;
        private TrayMenu? menu;

        /// <param name="currentMode">Menüde işaretlenecek varsayılan (son kullanılan) alıntı modu.</param>
        public TrayIcon(Func<SnipMode> currentMode, Action<SnipMode?> snip, Action show, Action open,
            Func<AppTheme> theme, Action<AppTheme> setTheme, Action settings, Action exit)
        {
            icon = AppIcon.CreateDrawingIcon(32);
            notifyIcon = new Forms.NotifyIcon
            {
                Icon = icon,
                Visible = true
            };
            notifyIcon.MouseClick += (_, e) =>
            {
                if (e.Button == Forms.MouseButtons.Left)
                    snip(null);
                else if (e.Button == Forms.MouseButtons.Right)
                    ShowMenu(new TrayMenu(currentMode(), theme(), m => snip(m), show, open, setTheme, settings, exit));
            };
        }

        /// <summary>Simgenin ipucu metnini geçerli dile çevirir (menü her açılışta yeniden oluşturulur).</summary>
        public void RefreshLanguage() => notifyIcon.Text = $"{BuildInfo.Product}\n{Loc.T("Tray_IconTip")}";

        private void ShowMenu(TrayMenu created)
        {
            menu?.Close();
            Drawing.Point cursor = Forms.Cursor.Position;
            menu = created;
            menu.Closed += (s, _) => { if (ReferenceEquals(menu, s)) menu = null; };
            menu.ShowAt(Forms.Screen.FromPoint(cursor), cursor);
        }

        public void ShowBalloon(string title, string text) =>
            notifyIcon.ShowBalloonTip(4000, title, text, Forms.ToolTipIcon.Info);

        public void Dispose()
        {
            menu?.Close();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            icon.Dispose();
        }
    }

    /// <summary>Uygulama simgesi (app.ico): pencere, tepsi ve Hakkında aynı dosyayı kullanır.</summary>
    internal static class AppIcon
    {
        private static readonly Uri Source = new("pack://application:,,,/NebulaSnapDesk;component/app.ico");

        public static Drawing.Icon CreateDrawingIcon(int size)
        {
            using var stream = Application.GetResourceStream(Source).Stream;
            return new Drawing.Icon(stream, size, size);
        }

        /// <summary>İstenen boydan küçük olmayan en küçük çizimi verir.</summary>
        public static BitmapSource CreateImageSource(int size)
        {
            using var stream = Application.GetResourceStream(Source).Stream;
            var frames = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
            return frames.OrderBy(f => f.PixelWidth).FirstOrDefault(f => f.PixelWidth >= size) ?? frames.MaxBy(f => f.PixelWidth)!;
        }
    }
}
