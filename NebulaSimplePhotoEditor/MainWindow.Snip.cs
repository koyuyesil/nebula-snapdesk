using NebulaSimplePhotoEditor.Localization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace NebulaSimplePhotoEditor
{
    /// <summary>
    /// Ekran alıntısı (serbest biçim, dikdörtgen, pencere, tam ekran), sistem tepsisi,
    /// her yerden çalışan kısayol (Ctrl+PrtSc), pano, kısa bildirimler ve kısayol yardımı.
    /// </summary>
    public partial class MainWindow
    {
        private const int SnipHotkeyId = 0xB001;
        private bool snipping;
        private bool hotkeyRegistered;

        private void InitializeTrayAndShortcuts()
        {
            Icon = AppIcon.CreateImageSource(64);
            tray = new TrayIcon(
                currentMode: () => settings.SnipMode,
                snip: m => StartSnip(m),
                show: ShowFromTray,
                open: () => { ShowFromTray(); ShowOpenDialog(); },
                settings: () => { ShowFromTray(); settingsPopup.IsOpen = true; },
                exit: ExitApplication);
            trayToggle.IsChecked = settings.CloseToTray;
            autoStartToggle.IsChecked = AutoStart.IsEnabled;

            SourceInitialized += (_, _) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd)?.AddHook(HotkeyHook);
                hotkeyRegistered = NativeMethods.RegisterHotKey(hwnd, SnipHotkeyId,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_NOREPEAT, NativeMethods.VK_SNAPSHOT);
            };
        }

        private IntPtr HotkeyHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == SnipHotkeyId)
            {
                handled = true;
                Dispatcher.BeginInvoke(() => StartSnip(null));
            }
            return IntPtr.Zero;
        }

        #region Ekran alıntısı

        private void Snip_Click(object sender, RoutedEventArgs e) => snipPopup.IsOpen = !snipPopup.IsOpen;

        private void SnipMode_Click(object sender, RoutedEventArgs e)
        {
            snipPopup.IsOpen = false;
            if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse(tag, out SnipMode m))
                StartSnip(m);
        }

        /// <summary>Ekran alıntısı alır; <paramref name="requested"/> null ise son kullanılan mod.</summary>
        private async void StartSnip(SnipMode? requested)
        {
            if (snipping || isBusy)
                return;
            snipping = true;
            SnipMode snipMode = requested ?? settings.SnipMode;
            if (requested is SnipMode chosen && chosen != settings.SnipMode)
            {
                settings.SnipMode = chosen;
                settings.Save();
            }

            bool wasShown = IsVisible && WindowState != WindowState.Minimized;
            BitmapSource? result = null;
            try
            {
                ExitMode();
                settingsPopup.IsOpen = false;
                snipPopup.IsOpen = false;
                if (IsVisible)
                {
                    // Pencere ekran görüntüsüne girmesin
                    Hide();
                    await Task.Delay(220);
                }

                Int32Rect area = ScreenCapture.VirtualScreen;
                BitmapSource screen = ScreenCapture.Capture(area);
                result = snipMode == SnipMode.FullScreen
                    ? screen
                    : SnipWindow.Run(screen, area, DeviceScale(), snipMode);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(null, Loc.F("Msg_SnipFailed", ex.Message), "Nebula", MessageBoxImage.Error);
            }
            finally
            {
                snipping = false;
            }

            if (result != null)
            {
                ShowFromTray();
                LoadUntitled(result, Loc.F("File_Screenshot", TimeStamp()), copyToClipboard: true);
            }
            else if (wasShown)
            {
                ShowFromTray();
            }
        }

        /// <summary>Dosya adında kullanılabilen, dilden bağımsız zaman damgası.</summary>
        private static string TimeStamp() =>
            DateTime.Now.ToString("yyyy-MM-dd HHmmss", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Piksel / DIP oranı (sistem DPI).</summary>
        private double DeviceScale()
        {
            if (PresentationSource.FromVisual(this)?.CompositionTarget is { } target)
                return target.TransformToDevice.M11;
            return VisualTreeHelper.GetDpi(this).DpiScaleX;
        }

        /// <summary>Kaydedilmemiş yeni bir resim yükler (ekran alıntısı, panodan yapıştırma).</summary>
        private void LoadUntitled(BitmapSource bitmap, string name, bool copyToClipboard)
        {
            if (copyToClipboard)
                TrySetClipboard(bitmap);
            if (!ConfirmDiscardChanges())
                return;

            ExitMode();
            undoHistory.Clear();
            redoHistory.Clear();
            current = bitmap;
            savedVersion = null;            // kaydedilmemiş
            currentPath = null;
            untitledName = name;
            imageFiles = new List<string>();
            currentIndex = -1;
            imageControl.Source = bitmap;
            FitWindowToImage(keepCenter: false);
            UpdateUi();
            ShowToast(copyToClipboard
                ? Loc.T("Toast_SnipCopied")
                : Loc.T("Toast_Pasted"));
        }

        #endregion

        #region Pano

        private void CopyToClipboard()
        {
            if (current == null)
                return;
            if (TrySetClipboard(current))
                ShowToast(Loc.T("Toast_Copied"));
        }

        private static bool TrySetClipboard(BitmapSource bitmap)
        {
            // Pano başka bir uygulama tarafından kısa süreliğine kilitli olabilir
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Clipboard.SetImage(bitmap);
                    return true;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    Thread.Sleep(40);
                }
            }
            return false;
        }

        private void PasteFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    string? file = Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(ImageProcessor.IsSupported);
                    if (file != null && ConfirmDiscardChanges())
                        OpenFile(file);
                    return;
                }
                if (Clipboard.ContainsImage() && Clipboard.GetImage() is BitmapSource image)
                    LoadUntitled(ImageProcessor.ToOpaqueIfInvisible(image), Loc.F("File_Pasted", TimeStamp()), copyToClipboard: false);
                else
                    ShowToast(Loc.T("Toast_ClipboardEmpty"));
            }
            catch (Exception ex)
            {
                MessageDialog.Show(this, Loc.F("Msg_PasteFailed", ex.Message), "Nebula", MessageBoxImage.Warning);
            }
        }

        #endregion

        #region Sistem tepsisi

        private void ShowFromTray()
        {
            if (!IsVisible)
                Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();
            ApplyAppearance(resizeWindow: false);   // gizliyken bulanıklık kaybolmuş olabilir
        }

        private void HideToTray()
        {
            ExitMode();
            Hide();
            if (!settings.TrayHintShown)
            {
                tray?.ShowBalloon(Loc.T("Tray_BalloonTitle"),
                    Loc.T("Tray_BalloonText"));
                settings.TrayHintShown = true;
                settings.Save();
            }
        }

        private void ExitApplication()
        {
            ShowFromTray();
            exitRequested = true;
            Close();
        }

        private void DisposeTray()
        {
            if (hotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(new WindowInteropHelper(this).Handle, SnipHotkeyId);
                hotkeyRegistered = false;
            }
            tray?.Dispose();
            tray = null;
        }

        private void TrayToggle_Click(object sender, RoutedEventArgs e)
        {
            settings.CloseToTray = trayToggle.IsChecked == true;
            settings.Save();
        }

        private void AutoStartToggle_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AutoStart.SetEnabled(autoStartToggle.IsChecked == true);
            }
            catch (Exception ex)
            {
                ShowToast(Loc.F("Toast_AutoStartFailed", ex.Message));
            }
            autoStartToggle.IsChecked = AutoStart.IsEnabled;
        }

        #endregion

        #region Bildirim ve yardım

        /// <param name="extraMs">Uzun ipuçları için varsayılan sürenin üstüne eklenecek bekleme.</param>
        private void ShowToast(string message, int extraMs = 0)
        {
            toastText.Text = message;
            var animation = new DoubleAnimationUsingKeyFrames();
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2600 + extraMs))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3000 + extraMs))));
            toast.BeginAnimation(OpacityProperty, animation);
        }

        private void Help_Click(object sender, RoutedEventArgs e) => ShowHelp(true);
        private void HelpOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ShowHelp(false);
            e.Handled = true;
        }

        private void ShowHelp(bool show) => helpOverlay.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        private void BuildHelp()
        {
            (string Group, (string Keys, string Action)[] Items)[] groups =
            {
                (Loc.T("Help_File"), new[]
                {
                    (Loc.T("Help_OpenKeys"), Loc.T("Help_Open")),
                    ("Ctrl+S", Loc.T("Help_SaveAs")),
                    ("Ctrl+C / Ctrl+V", Loc.T("Help_CopyPaste")),
                    ("← / →", Loc.T("Help_Folder")),
                }),
                (Loc.T("Help_Snip"), new[]
                {
                    ("Ctrl+N", Loc.T("Help_NewSnip")),
                    ("Ctrl+PrtSc", Loc.T("Help_SnipAnywhere")),
                    ("1 · 2 · 3 · 4", Loc.T("Help_SnipModes")),
                    (Loc.T("Help_TrayKeys"), Loc.T("Help_TrayAction")),
                }),
                (Loc.T("Help_Edit"), new[]
                {
                    ("Ctrl+Z / Ctrl+Y", Loc.T("Help_UndoRedo")),
                    ("C · P · B · E", Loc.T("Help_EditTools")),
                    ("L / R · H", Loc.T("Help_RotateFlip")),
                    ("Enter / Esc", Loc.T("Help_ApplyCancel")),
                }),
                (Loc.T("Help_Markup"), new[]
                {
                    ("K · V · S", Loc.T("Help_MarkTools")),
                    ("1 · 2 · 3", Loc.T("Help_MarkWidths")),
                    (Loc.T("Help_ShiftDragKeys"), Loc.T("Help_ShiftDrag")),
                    ("Ctrl+Z", Loc.T("Help_UndoStroke")),
                }),
                (Loc.T("Help_View"), new[]
                {
                    (Loc.T("Help_ZoomKeys"), Loc.T("Help_Zoom")),
                    ("F · Ctrl+0 / Ctrl+1", Loc.T("Help_FitActual")),
                    (Loc.T("Help_PanKeys"), Loc.T("Help_Pan")),
                    (Loc.T("Help_FullScreenKeys"), Loc.T("Help_FullScreen")),
                }),
            };

            helpGrid.ColumnDefinitions.Clear();
            helpGrid.RowDefinitions.Clear();
            helpGrid.Children.Clear();
            for (int c = 0; c < 2; c++)
                helpGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var columns = new[] { new StackPanel { Margin = new Thickness(0, 0, 28, 0) }, new StackPanel() };
            for (int g = 0; g < groups.Length; g++)
            {
                StackPanel column = columns[g < 3 ? 0 : 1];
                var header = new TextBlock
                {
                    Text = groups[g].Group,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 12,
                    Margin = new Thickness(0, column.Children.Count == 0 ? 0 : 12, 0, 4)
                };
                header.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                column.Children.Add(header);
                foreach (var (keys, action) in groups[g].Items)
                {
                    var row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var keyText = new TextBlock { Text = keys, FontSize = 12, Margin = new Thickness(0, 2, 12, 2) };
                    keyText.SetResourceReference(TextBlock.ForegroundProperty, "ChromeForeground");
                    var actionText = new TextBlock { Text = action, FontSize = 12, Margin = new Thickness(0, 2, 0, 2) };
                    actionText.SetResourceReference(TextBlock.ForegroundProperty, "ChromeSecondary");
                    Grid.SetColumn(actionText, 1);
                    row.Children.Add(keyText);
                    row.Children.Add(actionText);
                    column.Children.Add(row);
                }
            }
            Grid.SetColumn(columns[1], 1);
            helpGrid.Children.Add(columns[0]);
            helpGrid.Children.Add(columns[1]);
        }

        #endregion
    }
}
